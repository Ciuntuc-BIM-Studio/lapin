/**
 * What the 3D view's overlays ask of the scene under the cursor
 * (docs/plan-3d-modelling.md): the cursor's ray, a model point on the screen,
 * the body the ray meets first (not what the storeys' cut, a section or the
 * section box takes away), the edges near the cursor for the snaps, and the
 * point on the active level. The move, the placing tools and the grips in 3D
 * share them with snap3d.ts.
 */

import * as THREE from 'three';
import type { Vec3 } from './camera';
import { useClip3d } from './section3d';
import { edgesOf, guideSegment, guidesOf } from './sketch/edges';
import { crossings3, ExtensionAcquirer, segsNearCursor, snap3, SNAP_REACH_PX, type Axis3, type Lock3, type Pt, type Ray3, type Seg3, type Snapped3 } from './snap3d';
import { useSession } from '../engine/session';
import { usePrefs } from '../app/prefs';
import type { PointCloudLayer } from './pointClouds3d';

export interface ViewRefs {
  camera: React.RefObject<THREE.Camera | null>;
  canvas: React.RefObject<HTMLElement | null>;
  scene: React.RefObject<THREE.Scene | null>;
}

/** A client point inside the view's canvas. */
export function insideView(canvas: HTMLElement | null, x: number, y: number): boolean {
  const r = canvas?.getBoundingClientRect();
  return !!r && x >= r.left && x <= r.right && y >= r.top && y <= r.bottom;
}

/** The ray under a client point. */
export function rayAt(v: ViewRefs, x: number, y: number): Ray3 | null {
  const c = v.camera.current, r = v.canvas.current?.getBoundingClientRect();
  if (!c || !r) return null;
  c.updateMatrixWorld();
  const ray = new THREE.Raycaster();
  ray.setFromCamera(new THREE.Vector2(((x - r.left) / r.width) * 2 - 1, -((y - r.top) / r.height) * 2 + 1), c);
  const o = ray.ray.origin, d = ray.ray.direction;
  return { origin: { x: o.x, y: o.y, z: o.z }, dir: { x: d.x, y: d.y, z: d.z } };
}

/** A model point on the view (px from its top left); null behind the camera. */
export function projector(v: ViewRefs): (p: Vec3) => Pt | null {
  const c = v.camera.current, r = v.canvas.current?.getBoundingClientRect();
  const q = new THREE.Vector3();
  if (c) c.updateMatrixWorld();
  return (p) => {
    if (!c || !r) return null;
    q.set(p.x, p.y, p.z).project(c);
    if (q.z > 1 || q.z < -1) return null;
    return { x: ((q.x + 1) / 2) * r.width, y: ((1 - q.y) / 2) * r.height };
  };
}

/** Whether a point is kept by the clipping planes the view cuts by (three's: kept where the distance is positive). */
const kept = (p: THREE.Vector3) => useClip3d.getState().planes.every((c) => c.normal[0] * p.x + c.normal[1] * p.y + c.normal[2] * p.z + c.constant >= -1e-4);

/** The element meshes drawn (their own, not instances), but those of `skip`. */
function meshes(scene: THREE.Scene | null, skip?: ReadonlySet<string>): THREE.Mesh[] {
  const out: THREE.Mesh[] = [];
  scene?.traverseVisible((o) => {
    const m = o as THREE.Mesh;
    const id = m.userData?.nodeId as string | undefined;
    if (!m.isMesh || !id || (m as THREE.InstancedMesh).isInstancedMesh || skip?.has(id)) return;
    out.push(m);
  });
  return out;
}

export interface Hit3 { point: Vec3; normal: Vec3 | null; nodeId: string }

/** The body the ray meets first, kept by the view's cuts; null over empty space. */
export function hitAt(scene: THREE.Scene | null, ray: Ray3, skip?: ReadonlySet<string>): Hit3 | null {
  const rc = new THREE.Raycaster(new THREE.Vector3(ray.origin.x, ray.origin.y, ray.origin.z), new THREE.Vector3(ray.dir.x, ray.dir.y, ray.dir.z));
  const h = rc.intersectObjects(meshes(scene, skip), false).find((x) => kept(x.point));
  if (!h) return null;
  const n = h.face ? h.face.normal.clone().transformDirection(h.object.matrixWorld) : null;
  return { point: { x: h.point.x, y: h.point.y, z: h.point.z }, normal: n ? { x: n.x, y: n.y, z: n.z } : null, nodeId: h.object.userData.nodeId as string };
}

/**
 * The linework under a client point (the shapes drafted on a view's plane, drawn in 3D: decision 312), within `tol` px of one of
 * its lines on the screen, the nearest; only those `accept` takes (forum topic 613: SWEEP's profile picked in 3D on whatever plane
 * it was drawn). Null when there is none.
 */
export function lineworkAt(v: ViewRefs, x: number, y: number, accept: (id: string) => boolean, tol = 8): string | null {
  const r = v.canvas.current?.getBoundingClientRect();
  const scene = v.scene.current;
  if (!r || !scene) return null;
  const project = projector(v);
  const cur = { x: x - r.left, y: y - r.top };
  const a = new THREE.Vector3(), b = new THREE.Vector3();
  let best: string | null = null, gap = tol;
  scene.traverseVisible((o) => {
    const l = o as THREE.LineSegments;
    const id = l.userData?.nodeId as string | undefined;
    if (!l.isLineSegments || typeof l.userData.linework !== 'string' || !id || !accept(id)) return;
    const pos = l.geometry?.getAttribute('position');
    if (!pos) return;
    for (let k = 0; k + 1 < pos.count; k += 2) {
      a.fromBufferAttribute(pos, k).applyMatrix4(l.matrixWorld);
      b.fromBufferAttribute(pos, k + 1).applyMatrix4(l.matrixWorld);
      if (!kept(a) && !kept(b)) continue;
      const p = project({ x: a.x, y: a.y, z: a.z }), q = project({ x: b.x, y: b.y, z: b.z });
      if (!p || !q) continue;
      const dx = q.x - p.x, dy = q.y - p.y, len2 = dx * dx + dy * dy;
      const t = len2 < 1e-9 ? 0 : Math.max(0, Math.min(1, ((cur.x - p.x) * dx + (cur.y - p.y) * dy) / len2));
      const d = Math.hypot(p.x + dx * t - cur.x, p.y + dy * t - cur.y);
      if (d < gap) { gap = d; best = id; }
    }
  });
  return best;
}

/** Where the ray meets the horizontal plane at `z`, in front of the camera; null when it runs away from it. */
export function onLevel(ray: Ray3, z: number): Vec3 | null {
  if (Math.abs(ray.dir.z) < 1e-9) return null;
  const t = (z - ray.origin.z) / ray.dir.z;
  return t > 0 ? { x: ray.origin.x + ray.dir.x * t, y: ray.origin.y + ray.dir.y * t, z } : null;
}

/** The sharp edges of the bodies whose box reaches the cursor on the screen (within `tol` px), but those of `skip`. */
export function segmentsNear(v: ViewRefs, cursor: Pt, skip?: ReadonlySet<string>, tol = 12, max = 20000): Seg3[] {
  const out: Seg3[] = [];
  const project = projector(v);
  const box = new THREE.Box3(), c = new THREE.Vector3(), a = new THREE.Vector3(), b = new THREE.Vector3();
  for (const m of meshes(v.scene.current, skip)) {
    if (!m.geometry) continue;
    if (!m.geometry.boundingBox) m.geometry.computeBoundingBox();
    box.copy(m.geometry.boundingBox!).applyMatrix4(m.matrixWorld);
    // The box's corners on the screen: the cursor within their bounds (a corner behind the camera: kept to be sure).
    let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity, behind = false;
    for (let i = 0; i < 8; i++) {
      c.set(i & 1 ? box.max.x : box.min.x, i & 2 ? box.max.y : box.min.y, i & 4 ? box.max.z : box.min.z);
      const s = project({ x: c.x, y: c.y, z: c.z });
      if (!s) { behind = true; break; }
      x0 = Math.min(x0, s.x); y0 = Math.min(y0, s.y); x1 = Math.max(x1, s.x); y1 = Math.max(y1, s.y);
    }
    if (!behind && (cursor.x < x0 - tol || cursor.x > x1 + tol || cursor.y < y0 - tol || cursor.y > y1 + tol)) continue;
    const e = edgesOf(m.geometry);
    for (let k = 0; k + 5 < e.length && out.length < max; k += 6) {
      a.set(e[k], e[k + 1], e[k + 2]).applyMatrix4(m.matrixWorld);
      b.set(e[k + 3], e[k + 4], e[k + 5]).applyMatrix4(m.matrixWorld);
      if (!kept(a) && !kept(b)) continue;
      out.push({ a: { x: a.x, y: a.y, z: a.z }, b: { x: b.x, y: b.y, z: b.z } });
    }
    if (out.length >= max) break;
  }
  out.push(...underlaysNear(v, cursor, tol, max - out.length));
  return out;
}

/**
 * An imported DXF's lines in 3D (decision 382, `underlays3d.ts`) passing within reach of the cursor on the screen, as
 * they lie in the model: walls traced over a DXF in 3D snap to its ends and lines, and a move to them.
 */
export function underlaysNear(v: ViewRefs, cursor: Pt, tol = 12, max = 4000): Seg3[] {
  const out: Seg3[] = [];
  const group = v.scene.current?.getObjectByName('cad-underlays');
  if (!group || !group.visible || max <= 0) return out;
  const project = projector(v);
  const reach = tol * 1.5;
  for (const c of group.children) {
    const ls = c as THREE.LineSegments;
    if (!ls.isLineSegments || !ls.visible) continue;
    const p = ls.geometry.getAttribute('position').array as Float32Array;
    for (let k = 0; k + 5 < p.length && out.length < max; k += 6) {
      const a = { x: p[k], y: p[k + 1], z: p[k + 2] }, b = { x: p[k + 3], y: p[k + 4], z: p[k + 5] };
      const sa = project(a), sb = project(b);
      if (!sa || !sb) continue;
      // The cursor's distance to the segment on the screen.
      const dx = sb.x - sa.x, dy = sb.y - sa.y, l2 = dx * dx + dy * dy;
      const t = l2 > 1e-9 ? Math.max(0, Math.min(1, ((cursor.x - sa.x) * dx + (cursor.y - sa.y) * dy) / l2)) : 0;
      if (Math.hypot(sa.x + dx * t - cursor.x, sa.y + dy * t - cursor.y) <= reach) out.push({ a, b });
    }
  }
  return out;
}

/**
 * The points of the clouds drawn near the cursor's ray (decision 396): within `tol` px of it on the screen, nearest the eye
 * first, kept by the view's cuts. The 3D's point snaps take them as they take an edge's ends.
 */
export function cloudPointsNear(v: ViewRefs, ray: Ray3, tol = 10, max = 6): Vec3[] {
  const layer = v.scene.current?.userData.pointClouds as PointCloudLayer | undefined;
  const c = v.camera.current, r = v.canvas.current?.getBoundingClientRect();
  if (!layer || !c || !r) return [];
  const persp = c as THREE.PerspectiveCamera, ortho = c as THREE.OrthographicCamera;
  // A pixel at a distance t along the ray, in metres.
  const reach = persp.isPerspectiveCamera
    ? ((k: number) => (t: number) => t * k)((2 * Math.tan((persp.fov * Math.PI) / 360) / r.height) * tol)
    : ((m: number) => () => m)(((ortho.top - ortho.bottom) / ortho.zoom / r.height) * tol);
  return layer.pointsNear(ray, reach, max, (p) => kept(new THREE.Vector3(p.x, p.y, p.z)));
}

/** The point cloud drawn under the cursor (its points or a splat's centre within `tol` px), for the 3D view's menu; null when none. */
export function cloudAt(v: ViewRefs, clientX: number, clientY: number, tol = 12): string | null {
  const layer = v.scene.current?.userData.pointClouds as PointCloudLayer | undefined;
  const ray = rayAt(v, clientX, clientY);
  const c = v.camera.current, r = v.canvas.current?.getBoundingClientRect();
  if (!layer || !ray || !c || !r) return null;
  const persp = c as THREE.PerspectiveCamera, ortho = c as THREE.OrthographicCamera;
  const reach = persp.isPerspectiveCamera
    ? ((k: number) => (t: number) => t * k)((2 * Math.tan((persp.fov * Math.PI) / 360) / r.height) * tol)
    : ((m: number) => () => m)(((ortho.top - ortho.bottom) / ortho.zoom / r.height) * tol);
  return layer.cloudNear(ray, reach, (p) => kept(new THREE.Vector3(p.x, p.y, p.z)));
}

/**
 * The grid's axes as the 3D view draws them (the group `grid-axes`, each line's `userData.gridAxis` its id grid#tag and
 * `userData.seg` its line on the grid's level), but those of `skip` (axes being moved): snapped to as edges, their
 * crossings as Intersection (forum topic 362, decision 1081).
 */
export function gridAxes3d(scene: THREE.Scene | null, skip?: ReadonlySet<string>): Seg3[] {
  const out: Seg3[] = [];
  const group = scene?.getObjectByName('grid-axes');
  if (!group || !group.visible) return out;
  for (const c of group.children) {
    const seg = c.userData?.seg as Seg3 | undefined;
    if (!seg || !c.visible || skip?.has(c.userData.gridAxis as string)) continue;
    out.push(seg);
  }
  return out;
}

/** The tape measure's guide lines (`LapinGuide` with two points), as long segments (sketch/edges.ts). */
export function guideLines3d(): Seg3[] {
  return guidesOf(useSession.getState().nodes).map(guideSegment).filter((s): s is [Vec3, Vec3] => !!s).map(([a, b]) => ({ a, b }));
}

/** The ends the Extension snap acquired in 3D (issue #189, decision 1133), shared by the 3D tools. */
const extensions3 = new ExtensionAcquirer();

/** The cursor in the 3D view, snapped (snap3d.ts): the edges near it, the body under it, the active level, the clouds' points. */
export function snapAt(v: ViewRefs, clientX: number, clientY: number, o: { level: number; base?: Vec3 | null; lock?: Lock3; skip?: ReadonlySet<string>; points?: Vec3[]; axes?: readonly Axis3[] }): Snapped3 | null {
  const r = v.canvas.current?.getBoundingClientRect();
  const ray = rayAt(v, clientX, clientY);
  if (!r || !ray) return null;
  const cursor = { x: clientX - r.left, y: clientY - r.top };
  const hit = hitAt(v.scene.current, ray, o.skip);
  const bodies = segmentsNear(v, cursor, o.skip);
  const grid = gridAxes3d(v.scene.current, o.skip);
  const guides = guideLines3d();
  const project = projector(v);
  // Where the grid's axes and the guide lines cross each other, or the bodies' edges near the cursor.
  const refs = [...grid, ...guides];
  const crossings = refs.length ? crossings3(refs, segsNearCursor(bodies, project, cursor, SNAP_REACH_PX * 2)) : [];
  const segs = [...bodies, ...grid];
  const extension = usePrefs.getState().snapModes.includes('extension');
  const snapped = snap3({
    cursor, ray, project, segs, points: [...(o.points ?? []), ...cloudPointsNear(v, ray)],
    crossings, guides, ...(extension ? { extensions: extensions3.list } : {}),
    face: hit?.point ?? null, level: onLevel(ray, o.level), base: o.base ?? null, lock: o.lock ?? null, axes: o.axes,
  });
  if (extension) extensions3.take(snapped, segs, performance.now());
  return snapped;
}
