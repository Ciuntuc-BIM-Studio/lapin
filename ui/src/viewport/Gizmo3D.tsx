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
 *
 * Where it shows (docs/plan-gizmo-universal.md): by `Display.gizmoMode` (off, Studio: its tab or Studio solids selected, always); and,
 * whatever the mode, for Move, Copy and Rotate started in the 3D view with a selection, which show only their own handles (arrows and
 * squares, or rings): a handle clicked, or X, Y, Z (Shift for the plane, the same key again for the gizmo's Local axis, a third time
 * to let go) holds a direction, the mouse previews along it and a click, or a typed value and Enter, does it; a click on the model
 * instead is the command's base point, as ever.
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import * as THREE from 'three';
import { notify, useUi } from '../app/store';
import { useDisplay } from '../app/display';
import { gridSnapStep, useGridScale } from '../app/prefs';
import { claimValue } from '../app/valueOwner';
import { execute, activeStorey, useSession } from '../engine/session';
import { num } from '../engine/model';
import { gizmoOpsFor } from '../platform/modules';
import { shownSelection } from '../platform/groups';
import { useCameraWhile, type Vec3 } from './camera';
import { carriedWith, endMove3d, useMove3d } from './moveIn3d';
import { cancel as cancelCommand, useCad } from './cad/session';
import { keyIsForField } from './overlayKeys';
import { useAxisDrag } from './axisDrag';
import { formatLength, parseLength } from './liveInput';
import { unit } from '../engine/unitsStore';
import { insideView, projector, rayAt, snapAt, type ViewRefs } from './scene3d';
import { objectSnapsOn } from './Grips3D';
import { t } from '../i18n';
import { frameOfView } from './workPlane';
import { useWorkPlane } from './sketch/sketch3d';
import { arrowMovable, useSubPick } from './subPick';
import {
  activeFor, holdOfActive, toggleActive, typedBy, typedMark, typedTaken, useGizmoAxis, type ActiveHandle,
  AXIS_COLOR, alongAxis, angleAbout, commandHandles, frameFor, gizmoShown, gizmoUsable, holdAxisOf, holdHandle, holdKeyTaken, inFrame, middle, moveRequest,
  nextHold, planeAxes, rayOnPlane, ringPoints, toStep, turnRequest, typedValue, upright, useGizmo, useGizmoHold, valueLabel, worthIt,
  type GizmoAxis, type GizmoCmd, type GizmoFrame, type GizmoHandle, type GizmoHold,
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
  const mode = useDisplay((d) => d.gizmoMode);
  const tab = useUi((s) => s.tab);
  const selected = useUi((s) => s.selected);
  const tool = useUi((s) => s.tool);
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const moving = useMove3d((s) => s.ids.length > 0);
  // Move or Copy waiting for its base point, or Rotate for its hinge, in the 3D view: the gizmo shows that command's handles.
  const moveCmd = useMove3d((s) => (s.ids.length > 0 && !s.base && !s.drag ? (s.copy ? 'copy' : 'move') : null));
  const rotateStep = useCad((s) => s.step?.gizmo ?? null);
  const cmd: GizmoCmd | null = moveCmd ?? (rotateStep ? 'rotate' : null);
  const cmdCopy = cmd === 'copy' || rotateStep === 'rotate-copy';
  const cmdRef = useRef(cmd);
  cmdRef.current = cmd;
  const hold = useGizmoHold((s) => s.hold);
  const axisDrag = useAxisDrag((s) => !!s.spec);
  const { space, pivot: pivotSet, pivotFor } = useGizmo();
  const workPlane = useWorkPlane((s) => s.plane?.planeId ?? null);
  const refs: ViewRefs = { camera, canvas, scene };
  const refsRef = useRef(refs);
  refsRef.current = refs;
  const [drag, setDragState] = useState<Drag | null>(null);
  const dragRef = useRef<Drag | null>(null);
  const setDrag = (d: Drag | null) => { dragRef.current = d; setDragState(d); };
  const [armed, setArmed] = useState<{ handle: GizmoHandle; text: string; held?: boolean } | null>(null);
  const armedRef = useRef(armed);
  armedRef.current = armed;
  /** The live value of a direction held by key (the mouse's, or the text typed). */
  const [preview, setPreviewState] = useState<Drag | null>(null);
  const previewRef = useRef<Drag | null>(null);
  const setPreview = (d: Drag | null) => { previewRef.current = d; setPreviewState(d); };
  /** Where the cursor was last (client px), and where the held direction's value is measured from. */
  const pointer = useRef<{ x: number; y: number; shift: boolean } | null>(null);
  const fromRef = useRef<Vec3 | null>(null);
  const spaceBefore = useRef<'world' | 'local' | 'plane' | null>(null);
  const [tick, setTick] = useState(0);

  const activeAll = useGizmoAxis((g) => g.active);
  const chosen = useMemo(() => selected.map((id) => nodes.get(id)).filter((n): n is NonNullable<typeof n> => !!n), [selected, nodes]);
  const usable = gizmoUsable(chosen, selected.length);
  // Edges, corners or lines of a solid picked: their own gizmo stands there instead (modules/studio/SubGizmo3D.tsx).
  const subPicked = useSubPick((s) => arrowMovable(s.picked));
  // Studio solids all (a module's free turns and scales: Studio's) are what the 'studio' mode looks for beside its tab.
  const opsAll = useMemo(() => (usable ? gizmoOpsFor(chosen) : null), [usable, chosen]);
  const passive = gizmoShown(mode, { studioTab: tab === 'studio', studioSelection: !!opsAll, subPick: false }) && !moving;
  const shown = usable && !tool && !axisDrag && !subPicked && (cmd ? true : passive);
  useCameraWhile(shown);
  const ops = shown ? opsAll : null;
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
  /** A ring about this axis is offered: any element turns about the upright, a module's own solids about any axis. */
  const canTurn = (a: GizmoAxis) => upright(frame[a]) || !!ops;
  const pivot = pivotSet && pivotFor === selKey ? pivotSet : box ? middle(box.min, box.max) : null;
  const frameRef = useRef(frame);
  frameRef.current = frame;
  const pivotRef = useRef(pivot);
  pivotRef.current = pivot;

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
  useEffect(() => {
    restore(); setDrag(null); setArmed(null); setPreview(null); releaseHold();
    // Move or Copy begun with an arrow (or a square) active: held on it at once, so a typed value goes along it (Blender's way).
    const a = activeFor(useGizmoAxis.getState().active, selKey);
    if (shown && a && (cmd === 'move' || cmd === 'copy')) {
      useGizmoAxis.setState({ active: null });
      holdOn(holdOfActive(a));
    }
  }, [selKey, shown, cmd]);
  // The active direction belongs to this selection: another selection lets it go.
  useEffect(() => { const a = useGizmoAxis.getState().active; if (a && !a.target.startsWith('sub:') && a.target !== selKey) useGizmoAxis.setState({ active: null }); }, [selKey]);

  const level = () => num(activeStorey() ?? undefined, 'elevation');
  /** The menu the cancelling right click would open, swallowed once. */
  const menuAfter = () => {
    const stop = (e: MouseEvent) => { e.preventDefault(); e.stopImmediatePropagation(); window.removeEventListener('contextmenu', stop, true); };
    window.addEventListener('contextmenu', stop, true);
    setTimeout(() => window.removeEventListener('contextmenu', stop, true), 600);
  };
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

  const applyRef = useRef<(d: Drag, copy: boolean) => Promise<void>>(async () => {});
  const apply = async (d: Drag, copyHeld: boolean) => {
    const h = d.handle;
    if (!pivot) return;
    const ids = [...selected];
    // The command that asked for the gizmo (Move, Copy, Rotate) ends with the operation: one command, one undo step.
    const command = cmd;
    const copy = copyHeld || cmdCopy;
    try {
      if (h.kind === 'move' || h.kind === 'plane') {
        if (!worthIt(h, { by: d.by })) return;
        const r = moveRequest(ids, d.by, copy);
        await execute(r.command, r.args);
        // A copy goes on as Copy's own does: the next click is another copy from the pivot, `*N` and `/N` make a row of the one made.
        if (command === 'copy') {
          useMove3d.setState({ base: pivot, at: { point: addk(pivot, d.by), kind: 'On level' }, lock: null, text: '', last: d.by });
        } else if (command === 'move') endMove3d();
      } else if (h.kind === 'turn') {
        if (!worthIt(h, { degrees: d.degrees })) return;
        const axis = frame[h.axis];
        const r = turnRequest(ids, pivot, axis, d.degrees, copy);
        if (r) await execute(r.command, r.args);
        else if (ops) await ops.turn(ids, pivot, axis, d.degrees);
        if (command === 'rotate') cancelCommand(true);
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

  applyRef.current = apply;
  /** Where a handle's value is measured from when it is held by key: the cursor's own place on the axis, the plane or the ring. */
  const originFor = (h: GizmoHandle, ray: ReturnType<typeof rayAt>): Vec3 => {
    if (!pivot) return { x: 0, y: 0, z: 0 };
    if (ray && h.kind === 'move') { const t = alongAxis(pivot, frame[h.axis], ray); return t != null ? addk(pivot, frame[h.axis], t) : pivot; }
    if (ray && h.kind === 'plane') return rayOnPlane(pivot, frame[h.normal], ray) ?? pivot;
    if (h.kind === 'turn') return (ray ? rayOnPlane(pivot, frame[h.axis], ray) : null) ?? addk(pivot, frame[planeAxes(h.axis)[0]], L);
    return pivot;
  };
  const blank = (h: GizmoHandle, from: Vec3, text: string): Drag => ({ handle: h, from, start: { x: 0, y: 0 }, moved: true, by: { x: 0, y: 0, z: 0 }, along: 0, plane: [0, 0], degrees: 0, factor: 1, text, snap: null });
  /** The held direction's value from the cursor (or the text typed): previewed on the screen. */
  const refreshHeld = () => {
    const a = armedRef.current;
    if (!a?.held || !pivot) return;
    const r = canvas.current?.getBoundingClientRect();
    const at = pointer.current ?? (r ? { x: r.left + r.width / 2, y: r.top + r.height / 2, shift: false } : null);
    if (!at) return;
    if (!fromRef.current) fromRef.current = originFor(a.handle, rayAt(refsRef.current, at.x, at.y));
    const d = follow(blank(a.handle, fromRef.current, a.text), at.x, at.y, at.shift);
    setPreview(d);
    carry(matrixOf(d));
  };
  const refreshRef = useRef(refreshHeld);
  refreshRef.current = refreshHeld;
  // A new direction (or the frame it is in) is measured from the cursor's place anew.
  useEffect(() => { fromRef.current = null; if (armed?.held) refreshRef.current(); }, [armed?.held, armed ? keyOf(armed.handle) : '', armed?.text, space]);

  /** Lets the held direction go (the gizmo's frame as it was before, the preview put back). */
  function releaseHold() {
    if (useGizmoHold.getState().hold) useGizmoHold.setState({ hold: null });
    if (spaceBefore.current) { useGizmo.setState({ space: spaceBefore.current }); spaceBefore.current = null; }
    fromRef.current = null;
  }
  /** X, Y or Z pressed (Shift: the plane): the world's axis, then the gizmo's Local one, then none. */
  const holdKey = (axis: GizmoAxis, shift: boolean) => {
    if (!cmd || !pivot) return;
    const prev = useGizmoHold.getState().hold;
    const next = nextHold(prev, axis, shift, cmd);
    if (next && cmd === 'rotate' && !canTurn(axis)) { notify('This turns about the vertical axis (Z) only.'); return; }
    if (!next) { releaseHold(); setArmed(null); setPreview(null); restore(); return; }
    holdOn(next);
  };
  /** A direction held in the running command (a key, a click on a handle, or the active arrow Move began with). */
  function holdOn(next: GizmoHold) {
    const c = cmdRef.current;
    if (!c) return;
    if (!useGizmoHold.getState().hold && spaceBefore.current == null) spaceBefore.current = useGizmo.getState().space;
    useGizmo.setState({ space: next.local ? 'local' : 'world' });
    useGizmoHold.setState({ hold: next });
    fromRef.current = null;
    setDrag(null);
    setArmed({ handle: holdHandle(next, c), text: '', held: true });
  }
  const holdKeyRef = useRef(holdKey);
  holdKeyRef.current = holdKey;
  /** The held direction applied as the preview stands (a click). */
  const applyHeld = (copy: boolean) => {
    const d = previewRef.current;
    const a = armedRef.current;
    if (!d || !a?.held) return;
    setArmed(null); setPreview(null); releaseHold();
    void apply(d, copy);
  };
  const applyHeldRef = useRef(applyHeld);
  applyHeldRef.current = applyHeld;

  // The command's keys and clicks while a direction can be held: X, Y, Z (only while the input box and the command line are empty,
  // so no keyword and no typed value loses a letter), the cursor's place, and the click that does it.
  useEffect(() => {
    if (!shown || !cmd) return;
    const onKey = (e: KeyboardEvent) => {
      const axis = holdAxisOf(e.key);
      if (!axis || e.repeat) return;
      if (keyIsForField(e, '[data-gizmo="typed"]')) return;
      const box = (e.target as HTMLElement | null)?.closest?.('[data-gizmo="typed"] input') as HTMLInputElement | null;
      if (!holdKeyTaken(e, box?.value ?? '', useCad.getState().buffer)) return;
      e.preventDefault(); e.stopImmediatePropagation();
      holdKeyRef.current(axis, e.shiftKey);
    };
    const onMove = (e: PointerEvent) => {
      pointer.current = { x: e.clientX, y: e.clientY, shift: e.shiftKey };
      if (armedRef.current?.held && !dragRef.current) refreshRef.current();
    };
    const onDown = (e: PointerEvent) => {
      if (e.button !== 0 || !armedRef.current?.held || !insideView(canvas.current, e.clientX, e.clientY)) return;
      if ((e.target as Element | null)?.closest?.('.mode-chip, .axis-drag-value, .grip3d, .gizmo3d-space, input, button')) return;
      e.preventDefault(); e.stopImmediatePropagation();
      applyHeldRef.current(e.ctrlKey || e.metaKey);
    };
    window.addEventListener('keydown', onKey, true);
    window.addEventListener('pointermove', onMove, true);
    window.addEventListener('pointerdown', onDown, true);
    return () => {
      window.removeEventListener('keydown', onKey, true);
      window.removeEventListener('pointermove', onMove, true);
      window.removeEventListener('pointerdown', onDown, true);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [shown, cmd, canvas]);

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
      if (!d.moved && !d.text) {
        restore();
        const h = d.handle;
        if (h.kind === 'move' || h.kind === 'plane') {
          const local = useGizmo.getState().space === 'local';
          // In Move or Copy: the click holds that direction, as X, Y, Z do. Else the arrow (or square) becomes the active one.
          if (cmdRef.current === 'move' || cmdRef.current === 'copy') holdOn(h.kind === 'move' ? { axis: h.axis, plane: false, local } : { axis: h.normal, plane: true, local });
          else useGizmoAxis.setState((g) => ({ active: toggleActive(g.active, selKey, h as ActiveHandle, local) }));
          return;
        }
        setArmed({ handle: h, text: '' });
        return;
      }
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
    // A right click while dragging cancels, as Blender's: everything back where it was, no menu.
    // A second button pressed while one is held comes as a pointermove with that button (Pointer Events' chorded buttons), a
    // first one as a pointerdown; either cancels.
    const onRight = (e: PointerEvent) => { if (e.button !== 2 || !dragRef.current) return; e.preventDefault(); e.stopImmediatePropagation(); setDrag(null); restore(); menuAfter(); };
    window.addEventListener('pointerdown', onRight, true);
    window.addEventListener('pointermove', onRight, true);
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
      window.removeEventListener('pointerdown', onRight, true);
      window.removeEventListener('pointermove', onRight, true);
      release();
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [!!drag]);

  // The active direction (no command, nothing dragged): a value typed goes along it and Enter moves (one undo step); Esc lets it go.
  const activeHere = shown && !cmd && !drag ? activeFor(activeAll, selKey) : null;
  const activeKeyStr = activeHere ? keyOf(activeHere.handle) : '';
  useEffect(() => {
    if (!activeHere) return;
    const release = claimValue({
      text: () => useGizmoAxis.getState().active?.text ?? '',
      set: (text) => {
        const a = useGizmoAxis.getState().active;
        if (!a || !typedTaken(text)) return;
        useGizmoAxis.setState({ active: { ...a, text } });
      },
      enter: () => {
        const a = useGizmoAxis.getState().active;
        if (!a?.text.trim()) return;
        const by = typedBy(a.handle, frameRef.current, a.text, (t) => parseLength(t));
        if (!by) { notify(a.handle.kind === 'plane' ? 'Type two distances: a, b.' : 'Type a distance.'); return; }
        useGizmoAxis.setState({ active: { ...a, text: '' } });
        const d = blank(a.handle, pivotRef.current ?? { x: 0, y: 0, z: 0 }, '');
        void applyRef.current({ ...d, by }, false);
      },
    });
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== 'Escape' || keyIsForField(e, '[data-gizmo]')) return;
      e.preventDefault(); e.stopImmediatePropagation();
      const a = useGizmoAxis.getState().active;
      useGizmoAxis.setState({ active: a?.text ? { ...a, text: '' } : null });
    };
    window.addEventListener('keydown', onKey, true);
    return () => { release(); window.removeEventListener('keydown', onKey, true); };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [!!activeHere, activeKeyStr, selKey]);

  if (!shown || !pivot || pxPerM <= 0) return null;
  const project = projector(refs);
  const o = project(pivot);
  if (!o) return null;
  const end = (a: GizmoAxis, k: number) => project(addk(pivot, frame[a], L * k));

  const press = (h: GizmoHandle) => (e: React.PointerEvent) => {
    if (e.button !== 0) return;
    e.stopPropagation(); e.preventDefault();
    setArmed(null); setPreview(null); releaseHold();
    const ray = rayAt(refs, e.clientX, e.clientY);
    let from = pivot;
    if (ray && h.kind === 'move') { const t = alongAxis(pivot, frame[h.axis], ray); if (t != null) from = addk(pivot, frame[h.axis], t); }
    else if (ray && h.kind === 'plane') from = rayOnPlane(pivot, frame[h.normal], ray) ?? pivot;
    else if (ray && h.kind === 'turn') from = rayOnPlane(pivot, frame[h.axis], ray) ?? addk(pivot, frame[planeAxes(h.axis)[0]], L);
    else if (h.kind === 'scale') from = h.axis === 'all' ? addk(addk(pivot, frame.x, L * 0.35), frame.y, L * 0.35) : addk(pivot, frame[h.axis], L * 0.62);
    setDrag({ handle: h, from, start: { x: e.clientX, y: e.clientY }, moved: false, by: { x: 0, y: 0, z: 0 }, along: 0, plane: [0, 0], degrees: 0, factor: 1, text: '', snap: null });
  };

  const active = drag?.handle ?? armed?.handle ?? activeHere?.handle ?? null;
  const lit = (h: GizmoHandle) => !!activeHere && !drag && keyOf(activeHere.handle) === keyOf(h);
  const dim = (h: GizmoHandle) => (active && keyOf(active) !== keyOf(h) ? 0.25 : 1);
  const live = drag ?? (armed?.held ? preview : null);
  // While dragging, what is typed shows as typed (Blender's numeric input), the distance it makes beside it.
  const label = live?.text && drag ? `${live.text} → ${valueLabel(live.handle, { along: live.along, by: live.plane, degrees: live.degrees, factor: live.factor }, formatLength)}`
    : live && (live.moved || live.text) ? valueLabel(live.handle, { along: live.along, by: live.plane, degrees: live.degrees, factor: live.factor }, formatLength) : null;
  const handles = commandHandles(cmd);
  const armedAt = armed ? (armed.handle.kind === 'move' || armed.handle.kind === 'scale' && armed.handle.axis !== 'all' ? end(armed.handle.axis as GizmoAxis, 1.15) : armed.handle.kind === 'turn' ? end(planeAxes(armed.handle.axis)[0], 0.8) : { x: o.x + 18, y: o.y + 18 }) : null;
  const applyTyped = () => {
    if (!armed) return;
    if (armed.held && !armed.text.trim()) { applyHeld(false); return; }
    const v = typedValue(armed.handle, armed.text, (t) => parseLength(t));
    if (v == null) return;
    const h = armed.handle;
    const d: Drag = { handle: h, from: pivot, start: { x: 0, y: 0 }, moved: true, by: { x: 0, y: 0, z: 0 }, along: 0, plane: [0, 0], degrees: 0, factor: 1, text: '', snap: null };
    if (h.kind === 'move' && typeof v === 'number') d.by = inFrame(frame, { [h.axis]: v });
    else if (h.kind === 'plane' && Array.isArray(v)) { const [a, b] = planeAxes(h.normal); d.by = inFrame(frame, { [a]: v[0], [b]: v[1] }); }
    else if (h.kind === 'turn' && typeof v === 'number') d.degrees = v;
    else if (h.kind === 'scale' && typeof v === 'number') d.factor = v;
    setArmed(null); setPreview(null); releaseHold();
    void apply(d, false);
  };
  const placeholder = armed ? (armed.handle.kind === 'move' ? 'Distance' : armed.handle.kind === 'plane' ? 'a, b' : armed.handle.kind === 'turn' ? 'Angle (°)' : 'Factor') : '';

  return (
    <>
      <svg className="grip-overlay gizmo3d" data-testid="gizmo3d">
        {handles.rings && AXES.filter(canTurn).map((a) => {
          const pts = ringPoints(pivot, frame, a, L * 0.78).map(project);
          if (pts.some((p) => !p)) return null;
          const d = pts.map((p, i) => `${i ? 'L' : 'M'}${p!.x.toFixed(1)},${p!.y.toFixed(1)}`).join('');
          const h: GizmoHandle = { kind: 'turn', axis: a };
          return (
            <g key={`turn-${a}`} opacity={dim(h)}>
              <path d={d} fill="none" stroke={AXIS_COLOR[a]} strokeWidth={2} opacity={0.75} pointerEvents="none" />
              <path d={d} className="grip3d gizmo3d-hit gizmo3d-ring" data-gizmo={`turn-${a}`} style={{ cursor: 'grab' }} onPointerDown={press(h)}><title>{t(`Turn about ${a.toUpperCase()}`)}</title></path>
            </g>
          );
        })}
        {handles.planes && AXES.map((n) => {
          const [a, b] = planeAxes(n);
          const q = [addk(addk(pivot, frame[a], L * 0.22), frame[b], L * 0.22), addk(addk(pivot, frame[a], L * 0.4), frame[b], L * 0.22), addk(addk(pivot, frame[a], L * 0.4), frame[b], L * 0.4), addk(addk(pivot, frame[a], L * 0.22), frame[b], L * 0.4)].map(project);
          if (q.some((p) => !p)) return null;
          const h: GizmoHandle = { kind: 'plane', normal: n };
          return <polygon key={`plane-${n}`} points={q.map((p) => `${p!.x},${p!.y}`).join(' ')} className={`grip3d gizmo3d-arrow${lit(h) ? ' active' : ''}`} data-gizmo={`plane-${n}`} opacity={dim(h)} style={{ cursor: 'move', fill: AXIS_COLOR[n], fillOpacity: lit(h) ? 0.7 : 0.35, stroke: AXIS_COLOR[n], strokeWidth: lit(h) ? 2.5 : 1.2 }} onPointerDown={press(h)}><title>{t('Move in the plane')}</title></polygon>;
        })}
        {handles.arrows && AXES.map((a) => {
          const tip = end(a, 1);
          if (!tip) return null;
          const h: GizmoHandle = { kind: 'move', axis: a };
          const s = handles.scale && ops?.scale ? end(a, 0.62) : null;
          return (
            <g key={`move-${a}`} opacity={dim(h)} className={`gizmo3d-arrow${lit(h) ? ' active' : ''}`}>
              <line x1={o.x} y1={o.y} x2={tip.x} y2={tip.y} stroke={AXIS_COLOR[a]} strokeWidth={lit(h) ? 4.5 : 3} strokeLinecap="round" pointerEvents="none" />
              <circle cx={tip.x} cy={tip.y} r={lit(h) ? 8 : 6.5} style={{ fill: AXIS_COLOR[a], stroke: '#fff', strokeWidth: 1.5 }} pointerEvents="none" />
              <line x1={o.x} y1={o.y} x2={tip.x} y2={tip.y} className="grip3d gizmo3d-hit" data-gizmo={`move-${a}`} style={{ cursor: 'move' }} onPointerDown={press(h)}><title>{lit(h) ? t('The active axis: type a distance and Enter, or Move; click it again or Esc to let it go') : t(`Move along ${a.toUpperCase()}`)}</title></line>
              <circle cx={tip.x} cy={tip.y} r={13} className="grip3d gizmo3d-tip" data-gizmo={`move-${a}-tip`} style={{ cursor: 'move' }} onPointerDown={press(h)} />
              {s && <rect x={s.x - 4.5} y={s.y - 4.5} width={9} height={9} className="grip3d" data-gizmo={`scale-${a}`} opacity={dim({ kind: 'scale', axis: a })} style={{ cursor: 'nesw-resize', fill: '#fff', stroke: AXIS_COLOR[a], strokeWidth: 2 }} onPointerDown={press({ kind: 'scale', axis: a })}><title>{t(`Scale along ${a.toUpperCase()}`)}</title></rect>}
            </g>
          );
        })}
        {handles.scale && ops?.scale && (() => {
          const c = project(addk(addk(pivot, frame.x, L * 0.35), frame.y, L * 0.35));
          return c ? <rect x={c.x - 5} y={c.y - 5} width={10} height={10} fill="#fff" stroke="#777" strokeWidth={2} className="grip3d" data-gizmo="scale-all" opacity={dim({ kind: 'scale', axis: 'all' })} style={{ cursor: 'nwse-resize' }} onPointerDown={press({ kind: 'scale', axis: 'all' })}><title>{t('Scale every way')}</title></rect> : null;
        })()}
        <circle cx={o.x} cy={o.y} r={5} fill="#fff" stroke="#333" strokeWidth={1.5} className="grip3d" data-gizmo="pivot" style={{ cursor: 'crosshair' }}
          onPointerDown={press({ kind: 'pivot' })} onDoubleClick={() => useGizmo.setState({ pivot: null, pivotFor: '' })}><title>{t('The pivot: drag it to a point of the model; a double click puts it back')}</title></circle>
        {hold && (hold.plane ? planeAxes(hold.axis) : [hold.axis]).map((a) => {
          // The held direction, long and bright through the pivot.
          const p = project(addk(pivot, frame[a], -L * 3)), q = project(addk(pivot, frame[a], L * 3));
          return p && q ? <line key={`hold-${a}`} data-gizmo={`hold-${a}`} x1={p.x} y1={p.y} x2={q.x} y2={q.y} stroke={AXIS_COLOR[a]} strokeWidth={3} strokeLinecap="round" pointerEvents="none" /> : null;
        })}
        {activeHere && !hold && (activeHere.handle.kind === 'plane' ? planeAxes(activeHere.handle.normal) : [activeHere.handle.axis]).map((a) => {
          // The active direction, long and dashed through the pivot.
          const p = project(addk(pivot, frame[a], -L * 3)), q = project(addk(pivot, frame[a], L * 3));
          return p && q ? <line key={`axis-${a}`} data-gizmo={`axis-${a}`} x1={p.x} y1={p.y} x2={q.x} y2={q.y} stroke={AXIS_COLOR[a]} strokeWidth={2} strokeDasharray="8 5" opacity={0.85} pointerEvents="none" /> : null;
        })}
        {live?.snap && <circle cx={live.snap.x} cy={live.snap.y} r={5} className="face-sketch-snap" fill="none" stroke="#e0a000" strokeWidth={2} pointerEvents="none" />}
      </svg>
      {label && <div className="axis-drag-value" style={{ left: o.x + 16, top: o.y - 34 }} data-gizmo="value" data-no-i18n><span>{label}</span></div>}
      {activeHere && (
        <div className="axis-drag-value gizmo3d-typed" style={{ left: o.x + 16, top: o.y - 34 }} data-gizmo="active-value">
          {activeHere.text ? <><span data-no-i18n>{activeHere.text}</span><span className="unit-mark" data-gizmo="unit" data-no-i18n>{typedMark(activeHere.handle, activeHere.text, unit())}</span></>
            : <span className="mode-hint">{activeHere.handle.kind === 'plane' ? 'Type a, b and Enter, or Move · Esc' : 'Type a distance and Enter, or Move · Esc'}</span>}
        </div>
      )}
      {armed && armedAt && (
        <div className="axis-drag-value" style={{ left: armedAt.x + 10, top: armedAt.y - 12 }} data-gizmo="typed">
          <input autoFocus value={armed.text} placeholder={placeholder} aria-label={placeholder}
            onChange={(e) => setArmed({ ...armed, text: e.target.value })}
            onKeyDown={(e) => {
              e.stopPropagation();
              if (e.key === 'Enter') applyTyped();
              // A held direction lets go first (what is typed first); the next Escape is the command's.
              else if (e.key === 'Escape') { if (armed.held) { if (armed.text) setArmed({ ...armed, text: '' }); else { setArmed(null); setPreview(null); releaseHold(); restore(); } } else setArmed(null); }
            }}
            onBlur={() => { if (!armed.held) setArmed(null); }} />
          <span className="unit-mark" data-gizmo="unit" data-no-i18n>{typedMark(armed.handle, armed.text, unit())}</span>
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
