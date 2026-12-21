/**
 * Direct editing in the 3D view: the selection's grips and reference lines
 * (the plan's, from every module), drawn over the scene at the height each
 * element stands at and dragged on that horizontal plane. The same editor as
 * the plan's: shared grips, Alt and Tab, Ctrl/⌘ to insert or remove a vertex,
 * typed lengths and angles, flip arrows. A grip dragged infers its point as
 * Move does (snap3d.ts, decision 399): an endpoint before a midpoint before an
 * edge within the reach on the screen, then the red and green axes through the
 * grip's start, a face, else its plane; the inference is marked and named at the
 * cursor, and a length or an angle typed shows in the live box.
 *
 * Besides the plan's grips, the 3D-only ones the modules give (Grip3D, decision 610): a wall's top and faces, a floor's
 * top, a roof's eave, each dragged along its own line (up, or across a wall), on a plane through it facing the camera.
 * The other elements' corners, middles and edges give the point it goes to (for a face, their faces too): their height,
 * or their place across; else the point of the line nearest the cursor, to the centimetre. The distance can be typed
 * (Enter takes it); letting go is one engine command, one undo step.
 *
 * Forum topic 401: with the object snaps off (F3, SNAP under the view) a grip takes no inference, it moves freely; the grid's
 * snap step (the plan's) rounds what it moves, a grid line's distance from where it is counted (`measure`) rather than the move.
 * A right-click on a grip gives its menu (Lapin's, never the browser's); a grip with temporary dimensions shows them while it is
 * dragged and, once let go or clicked, keeps them shown with their values to click and type, as a selected wall's.
 */

import { useEffect, useRef, useState } from 'react';
import * as THREE from 'three';
import type { NodeDto } from '../engine/protocol';
import { query, useSession } from '../engine/session';
import { num } from '../engine/model';
import { useUi } from '../app/store';
import { findTool, grips3dOf } from '../platform/modules';
import type { Grip3D, GripDim3, Vec2, Vec3 } from '../platform/module';
import { useCad } from './cad/session';
import { gridSnapStep } from '../app/prefs';
import { openContextMenu } from '../shell/ContextMenu';
import { Marks, type Shown } from './TempDimMarks';
import { runSteps } from './grips';
import { lineNearRay, type Ray3 } from './snap3d';
import { formatLength, liveBegin, liveClear, liveCursor, liveEnd, livePoint, liveTyped } from './liveInput';
import { dragStillShown, watchDrag3 } from './grip3dDrag';
import { t } from '../i18n';
import { useGripEditor } from './GripLayer';
import { useCamera } from './camera';
import { hitAt, projector, rayAt, snapAt } from './scene3d';
import { gripTarget, type Snapped3 } from './snap3d';
import { LiveBox } from './LiveBox';
import { useLive } from './liveInput';

/** The inferences a 3D grip takes: a height from what is near; across a wall, a face too. */
const HEIGHT_TAKES = new Set(['Endpoint', 'Midpoint', 'On edge']);
const FACE_TAKES = new Set(['Endpoint', 'Midpoint', 'On edge', 'On face']);

/** How far along a 3D grip's line the cursor takes it: the line's point nearest the cursor's ray (null: they run together). */
export function alongGrip(g: Pick<Grip3D, 'at' | 'dir'>, ray: Ray3): number | null { return lineNearRay(g.at, g.dir, ray); }

/** How far along a 3D grip's line a model point lies: what a snapped corner or face gives. */
export const alongOf = (g: Pick<Grip3D, 'at' | 'dir'>, p: { x: number; y: number; z: number }): number =>
  (p.x - g.at.x) * g.dir.x + (p.y - g.at.y) * g.dir.y + (p.z - g.at.z) * g.dir.z;

/** Whether the object snaps are on (F3, SNAP under the view; a one-off snap typed overrides): a 3D grip infers nothing when off. */
export function objectSnapsOn(c: { osnap: boolean; gridOnly: boolean; snapOverride: string | null } = useCad.getState()): boolean {
  return c.snapOverride ? c.snapOverride !== 'none' : c.osnap && !c.gridOnly;
}

/** A distance rounded to the snap step (0: as it is), counted from `measure` when given: a grid line's place, not its move. */
export function stepped(by: number, step: number, measure?: number): number {
  if (!(step > 0)) return by;
  const from = measure ?? 0;
  return Math.round(((Math.round((from + by) / step) * step) - from) * 1e6) / 1e6;
}

/** The height an element's grips stand at: its base (a floor's top, a beam's top, a roof's wall plate). */
function gripHeight(n: NodeDto | undefined, nodes: Map<string, NodeDto>): number {
  if (!n) return 0;
  const storey = n.storeyId ? nodes.get(n.storeyId) : undefined;
  const floor = num(storey, 'elevation'), top = floor + num(storey, 'height', 3);
  switch (n.type) {
    case 'IfcSlab': return floor + num(n, 'offset');
    case 'IfcBeam': return top + num(n, 'topOffset');
    case 'IfcRoof': return top + num(n, 'eaveOffset');
    default: return floor + num(n, 'baseOffset');
  }
}

export function Grips3D({ camera, canvas, scene }: { camera: React.RefObject<THREE.Camera | null>; canvas: React.RefObject<HTMLElement | null>; scene: React.RefObject<THREE.Scene | null> }) {
  const svg = useRef<SVGSVGElement>(null);
  const nodes = useSession((s) => s.nodes);
  const tool = findTool(useUi((s) => s.tool));
  // What the dragged grip infers now (marked at the cursor), and the height of its plane (the live box stands on it).
  const [snap, setSnap] = useState<Snapped3 | null>(null);
  const plane = useRef(0);
  const scaleRef = useRef(50);
  // The grip whose temporary dimensions stay shown once let go or clicked (forum topic 401): its owner and key.
  const [focus, setFocus] = useState<string | null>(null);
  const liveOwner = useLive((s) => s.owner);
  const selected = useUi((s) => s.selected);
  // The 3D-only grips (decision 610), the one dragged and how far, the one under the cursor.
  // `along`: how far a grip with a second way (`across`, a wall's top point) went that way.
  const [drag3, setDrag3State] = useState<{ grip: Grip3D; by: number; along: number } | null>(null);
  // The drag as it is now, for the window's watch (forum topic 487): set with the state, read by handlers called between renders.
  const dragRef = useRef<{ grip: Grip3D; by: number; along: number } | null>(null);
  const setDrag3 = (d: { grip: Grip3D; by: number; along: number } | null) => { dragRef.current = d; setDrag3State(d); };
  // The engine's ghost of the element as the drag would make it (Grip3D.preview, forum topic 392): its edges, model points by six.
  const [ghost, setGhost] = useState<{ key: string; edges: number[] } | null>(null);
  const asking = useRef<{ busy: boolean; next: { key: string; q: { query: string; args: Record<string, unknown> } } | null; epoch: number }>({ busy: false, next: null, epoch: 0 });
  const [hot3, setHot3] = useState<string | null>(null);
  // The camera followed only while there is something to place on screen: a selection, a drag, its ghost, a snap or a live box
  // (forum topic 391, decision 4250: with nothing selected the overlay was drawn again on every moving frame for nothing).
  const following = selected.length > 0 || !!drag3 || !!ghost || !!snap || !!liveOwner || !!focus;
  const cam = useCamera((c) => (following ? c : null)) ?? useCamera.getState();
  const key3 = (g: Grip3D) => `${g.owner}:${g.key}`;
  // A face's grip only on a face turned to the camera (the other is behind the element).
  const facing = (g: Grip3D) => {
    const c = camera.current;
    if (g.kind !== 'face' || g.bothSides || !c) return true;
    return (c.position.x - g.at.x) * g.dir.x + (c.position.y - g.at.y) * g.dir.y + (c.position.z - g.at.z) * g.dir.z > 0;
  };
  const grips3 = tool?.gesture ? [] : selected.flatMap((id) => { const n = nodes.get(id); return n?.editable ? grips3dOf(n) : []; }).filter((g) => facing(g) || key3(g) === (drag3 ? key3(drag3.grip) : null));
  const size = () => { const r = canvas.current?.getBoundingClientRect(); return { w: r?.width ?? 1, h: r?.height ?? 1, left: r?.left ?? 0, top: r?.top ?? 0 }; };
  const toScreen = (p: Vec2, z = 0) => {
    const c = camera.current;
    if (!c) return { x: -9999, y: -9999 };
    const v = new THREE.Vector3(p.x, p.y, z).project(c);
    if (v.z > 1 || v.z < -1) return { x: -9999, y: -9999 };
    const { w, h } = size();
    return { x: ((v.x + 1) / 2) * w, y: ((1 - v.y) / 2) * h };
  };
  const aim = (clientX: number, clientY: number, from: Vec2, z = 0): Vec2 => {
    const c = camera.current;
    if (!c) return from;
    plane.current = z;
    // Onto the other elements' corners, middles, edges and faces, or the axes through the grip's start (docs/plan-3d-modelling.md,
    // stage C; decision 399): Move's ranking, the point under them on the grip's plane.
    const snapped = objectSnapsOn() ? snapAt({ camera, canvas, scene }, clientX, clientY, { level: z, base: { x: from.x, y: from.y, z }, axes: ['red', 'green'], skip: new Set(useUi.getState().selected) }) : null;
    const to = gripTarget(snapped);
    setSnap(to ? snapped : null);
    if (to) return to;
    const { w, h, left, top } = size();
    const ray = new THREE.Raycaster();
    ray.setFromCamera(new THREE.Vector2(((clientX - left) / w) * 2 - 1, -((clientY - top) / h) * 2 + 1), c);
    const hit = ray.ray.intersectPlane(new THREE.Plane(new THREE.Vector3(0, 0, 1), -z), new THREE.Vector3());
    // To the grid's snap step, as a drag in plan snaps to its grid (none with the grid's snap off: where the cursor is).
    const st = gridSnapStep(scaleRef.current);
    return hit ? { x: stepped(hit.x, st), y: stepped(hit.y, st) } : from;
  };
  // Pixels per metre at the camera's target: what keeps shared grips together, and what the adaptive grid's snap step follows.
  const { h } = size();
  const scale = cam.ortho ? h / (2 * cam.distance * Math.tan(cam.fov / 2)) : h / (2 * Math.max(cam.distance, 0.1) * Math.tan(cam.fov / 2));
  scaleRef.current = scale;
  const editor = useGripEditor({
    viewIds: [], mode: 'plan', anyStorey: true, toScreen, aim, scale, svg,
    zOf: (owner) => gripHeight(owner ? nodes.get(owner) : undefined, nodes),
    disabled: !!tool?.gesture,
  });
  const project = projector({ camera, canvas, scene });
  const view = { camera, canvas, scene };
  const local = (e: { clientX: number; clientY: number }) => { const { left, top } = size(); return { x: e.clientX - left, y: e.clientY - top }; };
  /** The 3D grip under the cursor (within 8 px). */
  const hit3 = (e: { clientX: number; clientY: number }): Grip3D | null => {
    const p = local(e);
    let best: Grip3D | null = null, bd = 8;
    for (const g of grips3) {
      const q = project(g.at);
      const d = q ? Math.hypot(q.x - p.x, q.y - p.y) : Infinity;
      if (d < bd) { bd = d; best = g; }
    }
    return best;
  };
  /**
   * How far the cursor takes a grip with a second way (`across`): on the plane of its two ways, onto a corner, a middle or an edge
   * near (both ways), else where the cursor's ray meets the plane, each way to the snap step; Shift keeps `by` at 0.
   */
  const plane3 = (g: Grip3D, e: { clientX: number; clientY: number; shiftKey?: boolean }): { by: number; along: number } => {
    const a = g.across!;
    const snapped = objectSnapsOn() ? snapAt(view, e.clientX, e.clientY, { level: g.at.z, base: g.at, axes: [], skip: new Set(selected) }) : null;
    let by = 0, along = 0;
    if (snapped && HEIGHT_TAKES.has(snapped.kind)) {
      setSnap(snapped);
      by = alongOf(g, snapped.point); along = alongOf({ at: g.at, dir: a }, snapped.point);
    } else {
      setSnap(null);
      const ray = rayAt(view, e.clientX, e.clientY);
      const n = { x: g.dir.y * a.z - g.dir.z * a.y, y: g.dir.z * a.x - g.dir.x * a.z, z: g.dir.x * a.y - g.dir.y * a.x };
      const den = ray ? n.x * ray.dir.x + n.y * ray.dir.y + n.z * ray.dir.z : 0;
      if (ray && Math.abs(den) > 1e-9) {
        const k = (n.x * (g.at.x - ray.origin.x) + n.y * (g.at.y - ray.origin.y) + n.z * (g.at.z - ray.origin.z)) / den;
        const p = { x: ray.origin.x + ray.dir.x * k, y: ray.origin.y + ray.dir.y * k, z: ray.origin.z + ray.dir.z * k };
        by = stepped(alongOf(g, p), gridSnapStep(scale)); along = stepped(alongOf({ at: g.at, dir: a }, p), gridSnapStep(scale));
      } else if (ray) {
        // The plane seen edge on: up and down only.
        by = stepped(alongGrip(g, ray) ?? 0, gridSnapStep(scale));
      }
    }
    return { by: e.shiftKey ? 0 : by, along };
  };
  /** The engine's ghost for the grip moved so far (one query at a time, the latest move asked next). */
  const ask3 = (g: Grip3D, by: number, along: number) => {
    const q = g.preview?.(by, along);
    if (!q) return;
    const st = asking.current;
    st.next = { key: key3(g), q };
    if (st.busy) return;
    const run = () => {
      const job = st.next;
      if (!job) { st.busy = false; return; }
      st.next = null;
      st.busy = true;
      const epoch = st.epoch;
      void query<{ parts?: { edges?: number[] }[] }>(job.q.query, job.q.args).then((r) => {
        if (epoch === st.epoch && r?.parts) setGhost({ key: job.key, edges: r.parts.flatMap((p) => p.edges ?? []) });
      }, () => undefined).finally(run);
    };
    run();
  };
  const unghost = () => { asking.current.epoch++; asking.current.next = null; setGhost(null); };
  /** How far the cursor takes a 3D grip: onto what it infers near (a height, a place across), else along its line to the centimetre. */
  const by3 = (g: Grip3D, e: { clientX: number; clientY: number }): number => {
    const snapped = objectSnapsOn() ? snapAt(view, e.clientX, e.clientY, { level: g.at.z, base: g.at, axes: [], skip: new Set(selected) }) : null;
    const takes = g.kind === 'height' ? HEIGHT_TAKES : FACE_TAKES;
    const ray = rayAt(view, e.clientX, e.clientY);
    // A face is taken only when it is parallel to the one dragged (another wall's face, not the floor under the cursor).
    const parallel = () => { const h = ray ? hitAt(scene.current, ray, new Set(selected)) : null; return !!h?.normal && Math.abs(h.normal.x * g.dir.x + h.normal.y * g.dir.y + h.normal.z * g.dir.z) > 0.9; };
    if (snapped && takes.has(snapped.kind) && (snapped.kind !== 'On face' || parallel())) { setSnap(snapped); return alongOf(g, snapped.point); }
    setSnap(null);
    const t0 = ray ? alongGrip(g, ray) : null;
    // The snap step (none: free), counted from where the grip's distances are (a grid line's place from the wall's start).
    return t0 == null ? 0 : stepped(t0, gridSnapStep(scale), g.measure);
  };
  // Let go where it was taken: a click, which some grips answer (a terrain point made a control).
  const drop3 = (g: Grip3D, by: number, along = 0) => {
    if (g.dims) setFocus(key3(g));
    unghost();
    if (Math.abs(by) > 1e-6 || Math.abs(along) > 1e-6) void runSteps([g.step(by, along)]); else if (g.click) void runSteps([g.click()]);
  };
  /** A right-click on a 3D grip: its menu (forum topic 401); on a plan grip drawn in 3D, the plan's. The browser's never shows over a grip. */
  const menu3 = (e: React.MouseEvent) => {
    e.preventDefault();
    e.stopPropagation();
    const g = hit3(e);
    if (g?.menu?.length) { openContextMenu(e.clientX, e.clientY, g.menu.map((x) => ({ label: x.label, onSelect: () => void runSteps([x.run()]) }))); return; }
    editor.onContextMenu(e);
  };
  /** A 3D grip's temporary dimensions as the 2D marks draw them: each along its ends on the screen, `out` px off them the way `out` points. */
  const shown = (g: Grip3D, ds: GripDim3[]): Shown[] => ds.flatMap((d) => {
    const len = Math.hypot(d.b.x - d.a.x, d.b.y - d.a.y, d.b.z - d.a.z);
    const pa = project(d.a), pb = project(d.b), po = project({ x: d.a.x + d.out.x * 0.05, y: d.a.y + d.out.y * 0.05, z: d.a.z + d.out.z * 0.05 });
    if (!pa || !pb || !po || len < 1e-6) return [];
    const ol = Math.hypot(po.x - pa.x, po.y - pa.y);
    const n = ol > 1e-6 ? { x: (po.x - pa.x) / ol, y: (po.y - pa.y) / ol } : { x: 0, y: -1 };
    const at = (t: number): Vec3 => ({ x: d.a.x + ((d.b.x - d.a.x) * t) / len, y: d.a.y + ((d.b.y - d.a.y) * t) / len, z: d.a.z + ((d.b.z - d.a.z) * t) / len });
    return [{
      key: `${key3(g)}:${d.key}`, row: 0 as const, a: 0, b: len, steps: 1, value: d.value, data: { grip3d: g.key, dim: d.key },
      pt: (t: number, out: number) => { const q = project(at(t)) ?? pa; return { x: q.x + n.x * out, y: q.y + n.y * out }; },
      ...(d.title ? { valueTitle: d.title } : {}),
      commit: async (v: number) => { const st = d.set?.(v); if (st) await runSteps([st]); },
    }];
  });
  const down3 = (e: React.PointerEvent): boolean => {
    if (e.button !== 0) return false;
    const g = hit3(e);
    if (!g) return false;
    (e.target as Element).setPointerCapture?.(e.pointerId);
    setDrag3({ grip: g, by: 0, along: 0 });
    // The distance typed: a length along the grip's line (its sign the cursor's side), Enter takes it; on a plane (`across`), x the
    // second way and y the first (a wall's top point: along the wall, up).
    liveBegin('grip3d', { x: 0, y: 0 }, (p) => { drop3(g, g.across ? p.y : p.x, g.across ? p.x : 0); setDrag3(null); setSnap(null); liveEnd('grip3d'); });
    liveCursor({ x: 0, y: 0 });
    return true;
  };
  const move3 = (e: { clientX: number; clientY: number; shiftKey?: boolean }): boolean => {
    const drag3 = dragRef.current;
    if (!drag3) {
      const g = grips3.length ? hit3(e) : null;
      if ((g ? key3(g) : null) !== hot3) setHot3(g ? key3(g) : null);
      return !!g;
    }
    if (drag3.grip.across) {
      const m = plane3(drag3.grip, e);
      liveCursor({ x: m.along, y: m.by });
      const typed = livePoint({ ...useLive.getState(), cursor: { x: m.along, y: m.by } });
      const next = typed ? { by: typed.y, along: typed.x } : m;
      setDrag3({ ...drag3, ...next });
      ask3(drag3.grip, next.by, next.along);
      return true;
    }
    const raw = by3(drag3.grip, e);
    liveCursor({ x: raw, y: 0 });
    const typed = livePoint({ ...useLive.getState(), cursor: { x: raw, y: 0 } });
    const by = typed ? typed.x : raw;
    setDrag3({ ...drag3, by });
    ask3(drag3.grip, by, 0);
    return true;
  };
  const up3 = (): boolean => {
    const drag3 = dragRef.current;
    if (!drag3) return false;
    drop3(drag3.grip, drag3.by, drag3.along);
    setDrag3(null);
    setSnap(null);
    liveEnd('grip3d');
    return true;
  };
  /** Esc, a cancelled pointer, the grip gone (forum topic 487): the drag forgotten, nothing changed. */
  const cancel3 = () => {
    if (!dragRef.current) return;
    unghost();
    setDrag3(null);
    setSnap(null);
    liveEnd('grip3d');
  };
  // While a grip is dragged, the window holds it to its end (grip3dDrag.ts): moves and letting go outside the overlay, Esc.
  const live3 = useRef({ move3, up3, cancel3 });
  live3.current = { move3, up3, cancel3 };
  const dragging = !!drag3;
  useEffect(() => {
    if (!dragging) return;
    return watchDrag3(window, {
      dragging: () => !!dragRef.current,
      typed: () => liveTyped(useLive.getState()),
      overlay: () => svg.current,
      move: (e) => { live3.current.move3(e); },
      drop: () => { live3.current.up3(); },
      cancel: () => live3.current.cancel3(),
      clearTyped: liveClear,
    });
  }, [dragging]);
  // The dragged grip no longer the selection's (its element let go, deleted, undone): the drag is cancelled.
  const lost3 = !dragStillShown(drag3 ? key3(drag3.grip) : null, grips3.map(key3));
  useEffect(() => { if (lost3) live3.current.cancel3(); }, [lost3]);
  // Left with the view (2D and back): nothing held.
  useEffect(() => () => { if (dragRef.current) { asking.current.epoch++; liveEnd('grip3d'); } }, []);
  /** Where a 3D grip is when moved `by` along its line and `along` across (its second way). */
  const movedTo = (g: Grip3D, by: number, along = 0): Vec3 => {
    const a = g.across ?? { x: 0, y: 0, z: 0 };
    return { x: g.at.x + g.dir.x * by + a.x * along, y: g.at.y + g.dir.y * by + a.y * along, z: g.at.z + g.dir.z * by + a.z * along };
  };
  /** A 3D grip: a disc on a short stem along its line (both ways), its arrowheads pointing the ways it moves. */
  const shape3 = (g: Grip3D) => {
    const on = drag3 && key3(drag3.grip) === key3(g);
    const at = on ? movedTo(g, drag3!.by, drag3!.along) : g.at;
    const q = project(at), r = project({ x: at.x + g.dir.x * 0.01, y: at.y + g.dir.y * 0.01, z: at.z + g.dir.z * 0.01 });
    if (!q) return null;
    const l = r ? Math.hypot(r.x - q.x, r.y - q.y) : 0;
    const [ux, uy] = r && l > 1e-6 ? [(r.x - q.x) / l, (r.y - q.y) / l] : [0, -1];
    const [nx, ny] = [-uy, ux];
    const head = (k: number) => `M${q.x + ux * 15 * k} ${q.y + uy * 15 * k}L${q.x + ux * 9 * k + nx * 4} ${q.y + uy * 9 * k + ny * 4}L${q.x + ux * 9 * k - nx * 4} ${q.y + uy * 9 * k - ny * 4}Z`;
    const cls = `grip3d ${g.kind}${g.across ? ' plane' : ''}${g.marked ? ' marked' : ''}${on ? ' on' : hot3 === key3(g) ? ' hot' : ''}`;
    return (
      <g key={key3(g)} data-grip3d={g.key} data-owner={g.owner}>
        <line x1={q.x - ux * 10} y1={q.y - uy * 10} x2={q.x + ux * 10} y2={q.y + uy * 10} className="grip3d-stem" />
        <path d={`${head(1)}${head(-1)}`} className={cls} />
        <circle cx={q.x} cy={q.y} r={5} className={cls} />
        {/* Its badge (a hardscape corner's number, a picked terrain point's elevation; forum topic 230): beside it. */}
        {g.badge && <text x={q.x + nx * 12 + 6} y={q.y + ny * 12 - 6} className="grip-badge" data-no-i18n data-grip-badge={g.key}>{g.badge}</text>}
        <title>{g.title ? t(g.title) : null}</title>
      </g>
    );
  };
  const guide3 = drag3 && (Math.abs(drag3.by) > 1e-6 || Math.abs(drag3.along) > 1e-6) ? (() => {
    const g = drag3.grip, a = project(g.at), b = project(movedTo(g, drag3.by, drag3.along));
    return a && b ? { a, b } : null;
  })() : null;
  // The ghost's edges on the screen, while its grip is dragged.
  const ghostPath = ghost && drag3 && ghost.key === key3(drag3.grip) ? (() => {
    let d = '';
    const e = ghost.edges;
    for (let i = 0; i + 5 < e.length; i += 6) {
      const a = project({ x: e[i]!, y: e[i + 1]!, z: e[i + 2]! }), b = project({ x: e[i + 3]!, y: e[i + 4]!, z: e[i + 5]! });
      if (a && b) d += `M${a.x.toFixed(1)} ${a.y.toFixed(1)}L${b.x.toFixed(1)} ${b.y.toFixed(1)}`;
    }
    return d;
  })() : '';
  const mark = snap ? project(snap.point) : null;
  const guide = snap?.guide ? [project(snap.guide.from), project(snap.guide.to)] : null;
  const markClass = snap?.kind === 'Endpoint' ? 'sketch-end' : snap?.kind === 'Midpoint' ? 'sketch-mid' : snap?.kind === 'On edge' ? 'sketch-edge' : 'face-sketch-cursor';
  return (
    <>
      <svg ref={svg} className="grip-overlay" onContextMenu={menu3} onPointerDown={(e) => { if (down3(e) || editor.onPointerDown(e)) e.stopPropagation(); }}
        onPointerMove={(e) => { if (move3(e) && drag3) return; if (!editor.onPointerMove(e) && snap) setSnap(null); }} onPointerUp={() => { if (up3()) return; editor.onPointerUp(); setSnap(null); }} onPointerLeave={() => { editor.onPointerLeave(); if (!drag3) setHot3(null); }}>
        {editor.render}
        {grips3.map(shape3)}
        {(() => {
          // Temporary dimensions (forum topic 401): the dragged grip's, following it; else the one let go or clicked, live.
          const g = drag3?.grip.dims ? drag3.grip : !drag3 && focus ? grips3.find((x) => key3(x) === focus && x.dims) : undefined;
          return g?.dims ? <g data-testid="grip3d-dims"><Marks items={shown(g, g.dims(drag3 ? drag3.by : 0))} live={!drag3} /></g> : null;
        })()}
        {ghostPath && <path d={ghostPath} className="grip3d-ghost" data-testid="grip3d-ghost" pointerEvents="none" />}
        {guide3 && <g className="plan-preview" data-testid="grip3d-drag">
          <line x1={guide3.a.x} y1={guide3.a.y} x2={guide3.b.x} y2={guide3.b.y} className="grip3d-guide" />
          <text x={guide3.b.x + 12} y={guide3.b.y - 10}>{drag3!.grip.across ? `${formatLength(drag3!.along)} · ${drag3!.by > 0 ? '+' : ''}${formatLength(drag3!.by)}` : `${drag3!.by > 0 ? '+' : ''}${formatLength(drag3!.by)}`}</text>
        </g>}
        {mark && <g className="face-sketch">
          {guide?.[0] && guide[1] && <line x1={guide[0].x} y1={guide[0].y} x2={guide[1].x} y2={guide[1].y} className={`sketch-guide ${snap!.guide!.color}`} />}
          <circle cx={mark.x} cy={mark.y} r={snap!.kind === 'On face' ? 3 : 5} className={markClass} data-grip3d="mark" />
        </g>}
      </svg>
      {mark && snap && <div className={`face-sketch-snap-name ${snap.color ?? ''}`} style={{ left: mark.x + 10, top: mark.y + 8 }} data-grip3d="inference">{snap.kind}</div>}
      {liveOwner === 'grip' && <LiveBox toScreen={(p) => toScreen(p, plane.current)} />}
      {liveOwner === 'grip3d' && drag3 && <LiveBox toScreen={(p) => project(drag3.grip.across ? movedTo(drag3.grip, p.y, p.x) : movedTo(drag3.grip, p.x)) ?? { x: -9999, y: -9999 }} />}
    </>
  );
}
