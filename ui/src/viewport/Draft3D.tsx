/**
 * The command line's commands in the 3D view (decision 312; workPlane.ts): while
 * one runs, a left click places its point on the work plane (the active
 * storey's level, or the reference plane selected), aimed as on a plan (the
 * object snaps on the plan's cut lines and its drafts, ortho, the guides);
 * the preview, the snap and the guides are drawn over the model. The work
 * plane is automatic (decision 3801, autoPlane.ts): with no named plane, a
 * command's first point on a flat face takes that face's plane (found again,
 * never made twice), else the level; CPLANE and Pick a face name one. One chip
 * says which plane is drawn on. The right and middle buttons still turn and
 * move the view.
 */

import { SNAP_REACH_PX } from './snap3d';
import { screenPath } from './screenPath';
import { keyIsForField } from './overlayKeys';
import { useEffect, useMemo, useRef, useState } from 'react';
import { X } from 'lucide-react';
import * as THREE from 'three';
import type { Vec2 } from '../platform/module';
import { notify, select, useUi } from '../app/store';
import { pickTarget } from '../platform/groups';
import { hitAt, lineworkAt, rayAt as rayAt3 } from './scene3d';
import { activeStorey, execute, query, useSession } from '../engine/session';
import { useCameraWhile, type Vec3 } from './camera';
import { useDrawing } from './drawing';
import { useCadCanvas, snapShapes, type Aimed } from './cad/aim';
import { CadOverlay } from './cad/canvas';
import { CommandLine } from './cad/CommandLine';
import { cancel, clickPoint, feedElement, feedModel, feedPick, feedPoint, useCad } from './cad/session';
import { useTagHover } from './tagTarget';
import { nearestOnShape, type Shape } from './cad/shapes';
import { frameOfView, rayOnPlane, toPlane, toWorld, workPlaneView } from './workPlane';
import { axesInPlane, infer, type Inferred } from './sketch/inference';
import { edgesInPlane, guidesInPlane, guidesOf, sceneSegments } from './sketch/edges';
import { DirectInputSwitch } from './sketch/DirectInputSwitch';
import { clearWorkPlane, finishSketch, lookAtPlane, setWorkPlane, useWorkPlane } from './sketch/sketch3d';
import { autoChoice, choosesPlane, draftNear, facePlaneArgs, flatFaceOf, hitKey, onFacePlane, planeNameAt, setAutoPlane, whenHostIs, type Hit } from './autoPlane';
import './cplane';
import { middleOf, useAxisDrag } from './axisDrag';
import { boardKey, boardOf } from './sketch/board';
import { Docked } from '../shell/OverlayDock';
import { useGizmoHold } from './gizmoModel';

/** How far from a drafted shape a pick over a face still takes the face's plane (pixels). */
const PICK_REACH_PX = 10;

export function Draft3D({ camera, canvas, scene }: { camera: React.RefObject<THREE.Camera | null>; canvas: React.RefObject<HTMLElement | null>; scene: React.RefObject<THREE.Scene | null> }) {
  const command = useCad((s) => s.command);
  const sketch = useWorkPlane((s) => s.plane);
  // Placed on screen from the camera only while drafting or sketching (decision 3552): else just the command line.
  useCameraWhile(!!command || !!sketch);
  const nodes = useSession((s) => s.nodes);
  const selection = useUi((s) => s.selection);
  const planViewId = useUi((s) => s.planViewId);
  const storeyId = useUi((s) => s.storeyId) ?? activeStorey()?.id ?? null;
  const dragging = useAxisDrag((s) => !!s.spec);
  const work = useMemo(() => workPlaneView({ selection, planViewId, storeyId, sketch: sketch?.planeId }, nodes), [selection, planViewId, storeyId, sketch, nodes]);
  // A plane the user named (made active, or a reference plane selected): no face chooses another at a first point.
  const selectedPlane = selection ? nodes.get(selection) : undefined;
  const named = (!!sketch && !sketch.auto) || (selectedPlane?.type === 'LapinView' && selectedPlane.props.kind === 'plane');
  const namedRef = useRef(named);
  namedRef.current = named;
  // The plane a first point over the face under the cursor would take (the chip says it while the command waits).
  const [hoverPlane, setHoverPlane] = useState<string | null>(null);
  const frame = useMemo(() => (work ? frameOfView(work.id, nodes) : null), [work, nodes]);
  const active = !!command && !!frame && !!work;
  const drawing = useDrawing(active ? work!.id : null);
  // The sketch's face, lit and snapped to (its edges as the plane's own lines: the shared core of decision 374).
  const faceLines = useMemo((): Shape[] => {
    if (!frame || !sketch || sketch.planeId !== work?.id) return [];
    const o = sketch.outline ?? [];
    const pts = o.map((q) => toPlane(frame, q));
    // The face's outline, and the other bodies' edges lying in the plane (decision 375).
    const others = [...edgesInPlane(sceneSegments(scene.current, frame), frame).edges, ...guidesInPlane(guidesOf(nodes), frame).edges];
    return [...pts.map((a, i) => ({ type: 'line' as const, a, b: pts[(i + 1) % pts.length] })), ...others.map((e) => ({ type: 'line' as const, a: e.a, b: e.b }))];
  }, [sketch, frame, work, scene, nodes]);
  const [inferred, setInferred] = useState<Inferred | null>(null);
  // The plane gone (undone, another project): the sketch with it.
  useEffect(() => { if (sketch && !nodes.has(sketch.planeId) && !(sketch.planeId.startsWith('plan:') && nodes.has(sketch.planeId.slice(5)))) clearWorkPlane(); }, [sketch, nodes]);
  const [aimed, setAimed] = useState<Aimed | null>(null);
  const [scale, setScale] = useState(50);
  const [facePick, setFacePick] = useState(false);
  const { drafts } = useMemo(() => snapShapes(drawing), [drawing]);
  const scaleRef = useRef(scale);
  scaleRef.current = scale;
  const { aim, acquire } = useCadCanvas({
    viewId: active ? work!.id : null, drawing, scale, extra: faceLines,
    pickAny: (p) => {
      const tol = 8 / scaleRef.current;
      let best: { id: string; d: number } | null = null;
      for (const [id, list] of drafts) for (const s of list) { const d = nearestOnShape(s, p).dist; if (d <= tol && (!best || d < best.d)) best = { id, d }; }
      return best?.id ?? null;
    },
  });
  const aimRef = useRef(aim);
  aimRef.current = aim;
  const facePickRef = useRef(facePick);
  facePickRef.current = facePick;
  useEffect(() => { if (!command) { setAimed(null); setFacePick(false); setInferred(null); setHoverPlane(null); } }, [command]);
  const sketchRef = useRef(sketch);
  sketchRef.current = sketch;
  const faceLinesRef = useRef(faceLines);
  faceLinesRef.current = faceLines;

  const rectOf = () => canvas.current?.getBoundingClientRect() ?? null;
  const project = (p: THREE.Vector3): { x: number; y: number } | null => {
    const c = camera.current, r = rectOf();
    if (!c || !r) return null;
    c.updateMatrixWorld();
    const v = p.clone().project(c);
    return { x: ((v.x + 1) / 2) * r.width, y: ((1 - v.y) / 2) * r.height };
  };
  const toScreen = (p: Vec2) => {
    if (!frame) return { x: 0, y: 0 };
    const w = toWorld(frame, p);
    return project(new THREE.Vector3(w.x, w.y, w.z)) ?? { x: 0, y: 0 };
  };

  useEffect(() => {
    if (!active || !frame) return;
    const inside = (e: PointerEvent) => {
      const r = rectOf();
      return !!r && e.clientX >= r.left && e.clientX <= r.right && e.clientY >= r.top && e.clientY <= r.bottom;
    };
    const rayAt = (e: PointerEvent): THREE.Raycaster | null => {
      const c = camera.current, r = rectOf();
      if (!c || !r) return null;
      c.updateMatrixWorld();
      const ray = new THREE.Raycaster();
      ray.setFromCamera(new THREE.Vector2(((e.clientX - r.left) / r.width) * 2 - 1, -((e.clientY - r.top) / r.height) * 2 + 1), c);
      return ray;
    };
    /** The cursor on the work plane, and the plane's pixels per metre there (for the snaps' reach). */
    const rawAt = (e: PointerEvent): Vec2 | null => {
      const ray = rayAt(e);
      if (!ray) return null;
      const o = ray.ray.origin, d = ray.ray.direction;
      const p = rayOnPlane(frame, { x: o.x, y: o.y, z: o.z }, { x: d.x, y: d.y, z: d.z });
      if (!p) return null;
      const a = toWorld(frame, p), b = toWorld(frame, { x: p.x + 1, y: p.y });
      const sa = project(new THREE.Vector3(a.x, a.y, a.z)), sb = project(new THREE.Vector3(b.x, b.y, b.z));
      if (sa && sb) { const px = Math.hypot(sb.x - sa.x, sb.y - sa.y); if (px > 1e-6 && Math.abs(px - scaleRef.current) / scaleRef.current > 0.05) setScale(px); }
      return p;
    };
    let hoverFrame = 0, faceFrame = 0, faceAt = '', draftFrame = 0;
    /** A drafted shape under the cursor, on whatever plane it was drawn (forum topic 613: SWEEP's profile picked in 3D). */
    const draftAt = (cx: number, cy: number): string | null => {
      const nodes = useSession.getState().nodes;
      return lineworkAt({ camera, canvas, scene }, cx, cy, (id) => { const n = nodes.get(id); return n?.type === 'IfcAnnotation' && !!n.props.shape; });
    };
    /** What the cursor meets in the model: the element's triangle, or nothing. */
    const modelHit = (cx: number, cy: number): Hit | null => {
      const ray = rayAt3({ camera, canvas, scene }, cx, cy);
      const h = ray ? hitAt(scene.current, ray) : null;
      return h ? { nodeId: h.nodeId, point: h.point, normal: h.normal } : null;
    };
    /** While a command waits for the first point with no plane chosen: the plane the face under the cursor would give, said in the chip. */
    const hoverFace = (cx: number, cy: number) => {
      if (faceFrame) return;
      faceFrame = requestAnimationFrame(() => {
        faceFrame = 0;
        const hit = modelHit(cx, cy);
        const key = hitKey(hit);
        if (key === faceAt) return;
        faceAt = key;
        if (!key) { setHoverPlane(null); return; }
        void flatFaceOf(hit).then(planeNameAt).then((name) => { if (faceAt === key) setHoverPlane(name); });
      });
    };
    const onMove = (e: PointerEvent) => {
      if (e.buttons !== 0 || !inside(e) || facePickRef.current) return;
      const step = useCad.getState().step;
      if (choosesPlane({ step, named: namedRef.current, chosen: !!useWorkPlane.getState().plane?.auto })) hoverFace(e.clientX, e.clientY);
      // The element a step waiting for one would take, lit under the cursor (tagTarget.ts; the 3D view draws it).
      if (step?.hover && step.want === 'select' && !hoverFrame) {
        const [cx, cy] = [e.clientX, e.clientY];
        hoverFrame = requestAnimationFrame(() => {
          hoverFrame = 0;
          const ray = rayAt3({ camera, canvas, scene }, cx, cy);
          const id = (ray ? hitAt(scene.current, ray)?.nodeId : null) ?? null;
          if (useTagHover.getState().element !== id) useTagHover.setState({ element: id });
        });
      }
      // The drafted shape a pick taking them in 3D would take, lit under the cursor (forum topic 613).
      if (step?.want === 'pick' && step.draftsIn3d && !draftFrame) {
        const [cx, cy] = [e.clientX, e.clientY];
        draftFrame = requestAnimationFrame(() => {
          draftFrame = 0;
          const id = useCad.getState().step?.draftsIn3d ? draftAt(cx, cy) : null;
          if (useTagHover.getState().element !== id) useTagHover.setState({ element: id });
        });
      }
      const raw = rawAt(e);
      if (!raw) return;
      const a = inferOver(aimRef.current(raw, step?.base ?? null, { orthoHeld: e.shiftKey }), raw, step?.base ?? null);
      setAimed(a);
      useCad.setState({ cursor: a.point, aim: a });
    };
    /**
     * Where the CAD aim found nothing (no object snap, no guide, no ortho), the 3D sketch's inference: the model's axes
     * in the plane from the base (red, green, blue), and the edges' ways (magenta), as the direct tools infer them.
     */
    const inferOver = (a: Aimed, raw: Vec2, base: Vec2 | null): Aimed => {
      if (a.kind === 'point' || a.lock) { setInferred(null); return a; }
      const edges = faceLinesRef.current.map((l) => (l.type === 'line' ? { a: l.a, b: l.b } : null)).filter((x): x is { a: Vec2; b: Vec2 } => !!x);
      const i = infer({ raw, base, edges, axes: axesInPlane(frame.right, frame.up), tol: SNAP_REACH_PX / scaleRef.current });
      if (i.kind === 'On face') { setInferred(null); return a; }
      setInferred(i);
      return { ...a, point: i.point, kind: 'point' };
    };
    const onDown = (e: PointerEvent) => {
      if (e.button !== 0 || !inside(e)) return;
      if ((e.target as Element | null)?.closest?.('.mode-chip, .sketch-bar, .cad-line, .grip3d, .gizmo3d-space, input, button')) return;
      // A direction held by key on the gizmo (Rotate's rings): the click applies it, the gizmo's.
      if (useGizmoHold.getState().hold) return;
      e.stopPropagation(); e.preventDefault();
      if (facePickRef.current) { void planeOnFace(e); return; }
      if (choosing) return;
      const step = useCad.getState().step;
      // A step taking a point of the model (CPLANE's Face, 3Point): the face under the click, else the point on the work plane.
      if (step?.model) {
        const hit = modelHit(e.clientX, e.clientY);
        const raw = hit ? null : rawAt(e);
        const at = hit?.point ?? (raw ? toWorld(frame, raw) : null);
        if (at) feedModel({ id: hit?.nodeId ?? null, point: at, normal: hit?.normal ?? null });
        return;
      }
      // The command's first point with no plane named: the face under it chooses the plane (decision 3801).
      if (choosesPlane({ step, named: namedRef.current, chosen: !!useWorkPlane.getState().plane?.auto })) { void firstPoint(e); return; }
      // A pick step that takes elements by the ray (SUBTRACT; decision 4223): the body under the click, else the pick below.
      if (step?.want === 'pick' && step.elementsIn3d && step.element && !sketchRef.current) {
        const ray = rayAt3({ camera, canvas, scene }, e.clientX, e.clientY);
        const hit = ray ? hitAt(scene.current, ray) : null;
        if (hit?.nodeId && feedElement(hit.nodeId)) return;
      }
      // A pick that takes drafted shapes in 3D (SWEEP's profile, forum topic 613): the shape under the click, on whatever plane it lies.
      if (step?.want === 'pick' && step.draftsIn3d) {
        const id = draftAt(e.clientX, e.clientY);
        if (id && feedPick(id)) { useTagHover.setState({ element: null }); return; }
      }
      // A pick (a constraint's, a dimension's) with no plane named: a sketch on the face under it is picked there (in-app report #372).
      if (step?.want === 'pick' && !namedRef.current) { void pickOverFace(e); return; }
      // Selecting for a command typed in 3D (M, CO, RO, MI with nothing selected; decision 399): the body under the click,
      // as a click selects it in 3D, added to the selection; Enter goes on. What lies on the plane only (a draft) as before.
      if (step?.want === 'select' && !sketchRef.current) {
        const ray = rayAt3({ camera, canvas, scene }, e.clientX, e.clientY);
        const hit = ray ? hitAt(scene.current, ray) : null;
        // A step that takes elements (Match properties' source and targets, decision 490): the element itself, not the selection.
        if (step.element && hit?.nodeId) { feedElement(hit.nodeId); return; }
        const id = pickTarget(hit?.nodeId);
        if (id) { if (!useUi.getState().selected.includes(id)) select(id, true); return; }
      }
      const raw = rawAt(e);
      if (!step || !raw) return;
      const a = inferOver(aimRef.current(raw, step.base ?? null, { orthoHeld: e.shiftKey }), raw, step.base ?? null);
      void feedPoint(clickPoint(step, raw, a.point));
      acquire(a.point);
    };
    const onUp = (e: PointerEvent) => {
      if (e.button !== 0 || !inside(e)) return;
      if ((e.target as Element | null)?.closest?.('.mode-chip, .sketch-bar, .cad-line, input, button')) return;
      e.stopPropagation();
    };
    /**
     * The first point of a command with no plane named (decision 3801): on a flat face, that face's plane (found again, never
     * made twice) becomes the work plane and the point goes on it; with Shift and a plane before, that one; else the level, as before.
     */
    let choosing = false;
    const firstPoint = async (e: PointerEvent) => {
      choosing = true;
      try {
        const shift = e.shiftKey;
        const raw = rawAt(e);
        const hit = modelHit(e.clientX, e.clientY);
        const face = shift ? null : await flatFaceOf(hit);
        const choice = autoChoice({ face, shift, previous: useWorkPlane.getState().previous });
        const onPlane = async (planeId: string, name: string, at: (f: ReturnType<typeof frameOfView>) => Vec2 | null, outline?: Vec3[]) => {
          setAutoPlane({ planeId, name, outline });
          setHoverPlane(null);
          if (!(await whenHostIs(planeId))) return;
          const f = frameOfView(planeId, useSession.getState().nodes);
          const p = f ? at(f) : null;
          if (p && useCad.getState().step) { void feedPoint(p); acquire(p); }
        };
        if (choice.kind === 'face') {
          const r = await execute('view.create', facePlaneArgs(choice.face)) as { id?: string; name?: string } | null;
          if (!r?.id) return;
          const q = onFacePlane(choice.face);
          await onPlane(r.id, r.name ?? '', (f) => (f ? toPlane(f, q) : null), choice.face.outline);
          return;
        }
        if (choice.kind === 'previous') {
          const [cx, cy] = [e.clientX, e.clientY];
          await onPlane(choice.planeId, choice.name, (f) => {
            const ray = f ? rayAt3({ camera, canvas, scene }, cx, cy) : null;
            return f && ray ? rayOnPlane(f, ray.origin, ray.dir) : null;
          });
          return;
        }
        // The level: the point as any point is taken, aimed and snapped.
        const step = useCad.getState().step;
        if (!raw || !step) return;
        const a = inferOver(aimRef.current(raw, null, { orthoHeld: false }), raw, null);
        void feedPoint(a.point);
        acquire(a.point);
      } finally { choosing = false; }
    };
    /**
     * A pick over a face whose reference plane holds a drafted shape near the click (a line or a rectangle Studio's direct tools left
     * on a face): that plane becomes the auto work plane and the pick goes there, so a sketch on a face is constrained in 3D as one on
     * the level is (in-app report #372: it said "Nothing drafted there", the pick being looked for on the level only). Else as before.
     */
    const pickOverFace = async (e: PointerEvent) => {
      choosing = true;
      try {
        const hit = modelHit(e.clientX, e.clientY);
        const face = hit ? await flatFaceOf(hit) : null;
        const there = face ? await query<{ id?: string | null; name?: string }>('view.planeAt', { point: [face.point.x, face.point.y, face.point.z], normal: [face.normal.x, face.normal.y, face.normal.z], elementId: face.id }) : null;
        if (face && there?.id && there.id !== work?.id) {
          const nodes = useSession.getState().nodes;
          const f = frameOfView(there.id, nodes);
          const ray = f ? rayAt3({ camera, canvas, scene }, e.clientX, e.clientY) : null;
          const p = f && ray ? rayOnPlane(f, ray.origin, ray.dir) : null;
          if (p && draftNear(there.id, p, PICK_REACH_PX / scaleRef.current, nodes)) {
            setAutoPlane({ planeId: there.id, name: there.name ?? '', outline: face.outline });
            // The plane's drawing comes a moment after its host: the pick waits for the shape to be there (2 s at most).
            if (await whenHostIs(there.id)) {
              for (let i = 0; i < 40 && !useCad.getState().host?.pickDrafts?.(p)?.length; i++) await new Promise((r) => setTimeout(r, 50));
              // The cursor the level's aim left is on another plane: the pick means this point (constraintTools' `where`).
              useCad.setState({ cursor: p, aim: null });
              if (useCad.getState().step) void feedPoint(p);
            }
            return;
          }
        }
        const raw = rawAt(e);
        if (raw && useCad.getState().step) void feedPoint(raw);
      } finally { choosing = false; }
    };
    /** Pick a face: the face's plane (found again, never made twice) made the work plane, named, until × lets it go. */
    const planeOnFace = async (e: PointerEvent) => {
      setFacePick(false);
      const face = await flatFaceOf(modelHit(e.clientX, e.clientY));
      if (!face) { notify('There is no flat face there.'); return; }
      const r = await execute('view.create', facePlaneArgs(face)) as { id?: string; name?: string } | null;
      if (r?.id) setWorkPlane({ planeId: r.id, name: r.name ?? '', outline: face.outline, cplane: true });
    };
    window.addEventListener('pointermove', onMove, true);
    window.addEventListener('pointerdown', onDown, true);
    window.addEventListener('pointerup', onUp, true);
    return () => {
      if (hoverFrame) cancelAnimationFrame(hoverFrame);
      if (draftFrame) cancelAnimationFrame(draftFrame);
      if (faceFrame) cancelAnimationFrame(faceFrame);
      window.removeEventListener('pointermove', onMove, true);
      window.removeEventListener('pointerdown', onDown, true);
      window.removeEventListener('pointerup', onUp, true);
    };
  }, [active, frame, camera, canvas, scene, acquire]);
  // The drafted shape lit for a pick taking them in 3D, let go when the step ends (forum topic 613).
  const draftsStep = useCad((s) => !!s.step?.draftsIn3d);
  useEffect(() => { if (!draftsStep) return; return () => { useTagHover.setState({ element: null }); }; }, [draftsStep]);

  // The sketch's work plane with no command running: the board's rule (sketch/board.ts boardKey). Enter finishes it; Esc lets
  // the selection go first, then leaves the board keeping its work (Studio's sketch: the lines stay; a part's: written back).
  const board = sketch ? boardOf(sketch.planeId, nodes) : null;
  useEffect(() => {
    if (!sketch || command || dragging) return;
    const onKey = (e: KeyboardEvent) => {
      if (keyIsForField(e)) return;
      const b = boardOf(sketch.planeId, useSession.getState().nodes);
      if (!b) {
        // A plane CPLANE or Pick a face named stays until ×; the auto plane until Esc with no command (Enter repeats the command).
        if (sketch.cplane) return;
        if (e.key === 'Enter' && !sketch.auto) { e.preventDefault(); e.stopPropagation(); void finish(); }
        else if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); clearWorkPlane(); }
        return;
      }
      const selected = useUi.getState().selected.length > 0;
      const act = boardKey(e.key, { in3d: true, selected, board: b });
      if (!act) return;
      e.preventDefault(); e.stopPropagation();
      if (act === 'deselect') useUi.setState({ selected: [], selection: null });
      else if (act === 'leave') b.leave?.();
      else void b.finish();
    };
    window.addEventListener('keydown', onKey, true);
    return () => window.removeEventListener('keydown', onKey, true);
  });
  const finish = () => finishSketch(frame, sketch?.pick ? null : storeyId, () => cancel(true));
  const lookAt = () => { if (frame) lookAtPlane(frame.normal, sketch?.outline?.length ? middleOf(sketch.outline) : frame.origin); };
  const sketchFace = (() => {
    const o = sketch?.planeId === work?.id ? sketch?.outline : undefined;
    if (!o || dragging) return null;
    return screenPath(o.map((q) => project(new THREE.Vector3(q.x, q.y, q.z))), true);
  })();
  // One chip says the plane drawn on (decision 3801): auto (the face under the first point, else the level), named (CPLANE, Pick a
  // face, a reference plane selected), or a sketch's (Studio's Sketch on face, with Finish sketch). A board's own bar is drawn by its
  // module (Studio's Board3D) instead.
  const mode: 'auto' | 'named' | 'sketch' = !sketch ? (named ? 'named' : 'auto') : sketch.auto ? 'auto' : sketch.cplane ? 'named' : 'sketch';
  const planeName = sketch?.name ?? (named ? work?.name : null) ?? (hoverPlane ?? work?.name ?? '');
  const isRefPlane = !!work && nodes.get(work.id)?.props.kind === 'plane';
  const openIn2d = () => {
    if (!work) return;
    if (isRefPlane) useUi.setState({ view: 'drawing', drawingViewId: work.id });
    else useUi.setState({ view: 'plan' });
  };
  const letGo = () => {
    if (sketch && mode === 'sketch') cancel(true);
    if (sketch) clearWorkPlane();
    else if (named) useUi.setState({ selection: null, selected: [] });
  };
  const chipHint = mode === 'sketch'
    ? (!command ? 'Draw with Line, Rectangle, Circle or Arc (or the command line); Enter finishes, Esc leaves' : null)
    : mode === 'auto' && !sketch ? 'The face under the first point, else the level; Shift: the previous plane'
      : mode === 'auto' ? 'Esc with no command goes back to auto' : null;
  const workChip = (!dragging && !board && (sketch || command)) ? (
    <Docked at="bc" order={3}>
      <div className={`axis-drag-chip mode-chip work-plane-chip${mode === 'sketch' ? ' sketch-chip' : ''}`} data-draft3d={sketch && !sketch.auto && !sketch.cplane ? 'sketch' : 'plane'} data-workplane={mode}>
        <span>Work plane:</span><span data-no-i18n>{planeName}</span>
        <span className="mode-tag">{mode === 'auto' ? 'Auto' : mode === 'named' ? 'Named' : 'Sketch'}</span>
        {chipHint && <span className="mode-hint">{chipHint}</span>}
        {command && mode !== 'sketch' && <button type="button" className={`toggle${facePick ? ' active' : ''}`} aria-pressed={facePick} data-draft3d="face"
          title="Click a face of the model: its plane is the work plane until you let it go (found again if it was made before)" onClick={() => setFacePick((v) => !v)}>Pick a face</button>}
        {mode === 'sketch' && <button type="button" className="toggle" data-draft3d="finish" title="Finish sketch: the closed shape drawn gets the push/pull arrow (Enter)" onClick={() => void finish()}>Finish sketch</button>}
        <DirectInputSwitch view3d />
        {frame && <button type="button" className="toggle" data-draft3d="look" title="Look at plane: the view square to it" onClick={lookAt}>Look at plane</button>}
        {work && (sketch || named) && <button type="button" className="toggle" data-draft3d="open2d" title="Open the plane in a 2D view, to draw on it there" onClick={openIn2d}>Open in 2D</button>}
        {(sketch || named) && <button type="button" className="mode-close" data-draft3d="letgo" title="Let the plane go: back to the auto work plane (Esc for the auto plane)" aria-label="Let the plane go" onClick={letGo}><X size={12} /></button>}
      </div>
    </Docked>
  ) : null;
  const facePathEl = sketchFace ? <svg className="grip-overlay face-sketch" data-draft3d="face"><path d={sketchFace} className="face-sketch-face" /></svg> : null;
  const inferPt = inferred && frame ? toScreen(inferred.point) : null;
  const inferGuide = inferred?.guide && frame ? [toScreen(inferred.guide.from), toScreen(inferred.guide.to)] : null;
  const inferEl = inferred && inferPt ? (
    <>
      <svg className="grip-overlay face-sketch">
        {inferGuide && <line x1={inferGuide[0].x} y1={inferGuide[0].y} x2={inferGuide[1].x} y2={inferGuide[1].y} className={`sketch-guide ${inferred.guide!.color}`} />}
      </svg>
      <div className={`face-sketch-snap-name ${inferred.color ?? ''}`} style={{ left: inferPt.x + 10, top: inferPt.y + 8 }}>{inferred.kind}</div>
    </>
  ) : null;

  // The command line in 3D too, as on a plan: what is typed, the prompt.
  if (!command) return <>{facePathEl}{workChip}<CommandLine floating /></>;
  if (!active) {
    return (
      <>
        <Docked at="bc" order={3}>
          <div className="axis-drag-chip mode-chip" data-draft3d="none">
            <span>Choose a storey, or select a reference plane, to draft in 3D</span>
          </div>
        </Docked>
        <CommandLine floating />
      </>
    );
  }
  return (
    <>
      {facePathEl}
      <svg className="grip-overlay draft-3d" data-draft3d="overlay">
        <CadOverlay aimed={aimed} toScreen={toScreen} />
      </svg>
      {inferEl}
      {workChip}
      <CommandLine floating />
    </>
  );
}
