/**
 * The shell's body in the 3D view while its edit mode is on (decision 3750; docs/plan-shell-volume.md §2.2, §2.6): each storey's
 * footprint drawn as a translucent band from its level to the next, outlined at the storeys' levels (where the body is cut), the
 * knives as vertical planes on their storeys, the storey being edited brighter. The built elements are the scope's faded ghosts
 * (ScopeBar), as in plan. In the Body step a façade face is pushed or pulled by dragging it: limited to its storey's band, through
 * the plan's own push (Shift: this storey and above). Nothing is drawn outside edit mode, and the few meshes it adds are rebuilt
 * only when the draft changes, so the view of a large model is not slowed.
 */

import { useEffect, useRef, useState } from 'react';
import * as THREE from 'three';
import type { Overlay3DProps } from '../../../platform/module';
import { useScope } from '../../../platform/scope';
import { useUi } from '../../../app/store';
import { insideView, rayAt, type ViewRefs } from '../../../viewport/scene3d';
import { bodyFaces, faceAtRay, faceDrag, knifePlanes, pushOp, type BodyFace } from './edit';
import { outward, type ShellRead } from './read';
import { shellOp, useShell } from './tool';

const BODY = 0xb98a5c, CURRENT = 0xe07b2a, KNIFE = 0x7a3e9d, PREVIEW = 0x2f7de1;

/** A face moved `by` along its outward normal: its four corners. */
function quad(f: BodyFace, by = 0): number[] {
  const [nx, ny] = outward(f.seg);
  const [ax, ay] = [f.seg.a[0] + nx * by, f.seg.a[1] + ny * by], [bx, by2] = [f.seg.b[0] + nx * by, f.seg.b[1] + ny * by];
  return [ax, ay, f.z0, bx, by2, f.z0, bx, by2, f.z1, ax, ay, f.z0, bx, by2, f.z1, ax, ay, f.z1];
}

/** The body as objects of the scene: two translucent meshes (the other storeys, the current one), the cut outlines, the knives. */
export function bodyGroup(read: ShellRead, current: number, preview: { face: BodyFace; by: number } | null): THREE.Group {
  const group = new THREE.Group();
  group.name = 'shell-body';
  const mats: THREE.Material[] = [];
  const mesh = (pos: number[], color: number, opacity: number) => {
    if (pos.length === 0) return;
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
    const m = new THREE.MeshBasicMaterial({ color, transparent: true, opacity, depthWrite: false, side: THREE.DoubleSide });
    mats.push(m);
    const o = new THREE.Mesh(g, m);
    o.raycast = () => undefined;
    o.renderOrder = 4;
    group.add(o);
  };
  const faces = bodyFaces(read);
  mesh(faces.filter((f) => f.storey !== current).flatMap((f) => quad(f)), BODY, 0.16);
  mesh(faces.filter((f) => f.storey === current).flatMap((f) => quad(f)), CURRENT, 0.3);
  mesh(knifePlanes(read).flatMap((k) => [k.a[0], k.a[1], k.z0, k.b[0], k.b[1], k.z0, k.b[0], k.b[1], k.z1, k.a[0], k.a[1], k.z0, k.b[0], k.b[1], k.z1, k.a[0], k.a[1], k.z1]), KNIFE, 0.18);
  if (preview) mesh(quad(preview.face, preview.by), PREVIEW, 0.45);
  // The outlines at the storeys' levels: each footprint at its floor and at its top, where the body is cut.
  const lines: number[] = [];
  read.storeys.forEach((s) => {
    for (const seg of s.segments) for (const z of [s.elevation, s.elevation + s.height]) lines.push(seg.a[0], seg.a[1], z, seg.b[0], seg.b[1], z);
  });
  const lg = new THREE.BufferGeometry();
  lg.setAttribute('position', new THREE.Float32BufferAttribute(lines, 3));
  const lm = new THREE.LineBasicMaterial({ color: BODY, transparent: true, opacity: 0.9 });
  mats.push(lm);
  const ls = new THREE.LineSegments(lg, lm);
  ls.raycast = () => undefined;
  ls.renderOrder = 5;
  group.add(ls);
  group.userData.dispose = () => {
    group.traverse((o) => { if (o instanceof THREE.Mesh || o instanceof THREE.LineSegments) o.geometry.dispose(); });
    for (const m of mats) m.dispose();
  };
  return group;
}

export function Shell3D({ camera, canvas, scene, invalidate }: Overlay3DProps) {
  const on = useScope((s) => s.scope?.kind === 'Shell');
  const read = useShell((s) => s.read);
  const current = useShell((s) => s.storey);
  const step = useShell((s) => s.step);
  const [preview, setPreview] = useState<{ face: BodyFace; by: number } | null>(null);
  // The view makes its scene after its overlays first mount: wait for it.
  const [ready, setReady] = useState(false);
  useEffect(() => {
    if (ready || !on) return;
    let frame = 0;
    const look = () => { if (scene?.current) setReady(true); else frame = requestAnimationFrame(look); };
    look();
    return () => cancelAnimationFrame(frame);
  }, [scene, ready, on]);
  useEffect(() => {
    const s = scene?.current;
    if (!on || !ready || !s || !read) return;
    const group = bodyGroup(read, current, preview);
    s.add(group);
    const host = canvas.current;
    // For the guide's scenes: how many faces the body shows.
    if (host) host.dataset.shellBody = String(bodyFaces(read).length);
    invalidate?.current?.();
    return () => {
      s.remove(group);
      if (host) delete host.dataset.shellBody;
      (group.userData.dispose as () => void)();
      invalidate?.current?.();
    };
  }, [on, ready, scene, canvas, invalidate, read, current, preview]);

  // The Body step: a façade face pressed is dragged along its normal, on its storey's band.
  const refs = useRef<ViewRefs>({ camera, canvas, scene: scene ?? { current: null } });
  refs.current = { camera, canvas, scene: scene ?? { current: null } };
  useEffect(() => {
    if (!on || step !== 'body') return;
    let press: { face: BodyFace; hit: { x: number; y: number; z: number }; x: number; y: number; moved: boolean; by: number } | null = null;
    const onDown = (e: PointerEvent) => {
      if (e.button !== 0 || !insideView(canvas.current, e.clientX, e.clientY) || useUi.getState().tool) return;
      if ((e.target as Element | null)?.closest?.('input, button, select, textarea, .scope-bar')) return;
      const r = useShell.getState().read;
      const ray = rayAt(refs.current, e.clientX, e.clientY);
      if (!r || !ray) return;
      const hit = faceAtRay(bodyFaces(r), ray.origin, ray.dir);
      if (!hit) return;
      e.stopPropagation(); e.preventDefault();
      press = { face: hit.face, hit: hit.point, x: e.clientX, y: e.clientY, moved: false, by: 0 };
      useShell.setState({ storey: hit.face.storey, selected: hit.face.seg.id, part: null, knife: null, message: null });
    };
    const onMove = (e: PointerEvent) => {
      if (!press) return;
      e.stopPropagation();
      if (!press.moved && Math.hypot(e.clientX - press.x, e.clientY - press.y) < 5) return;
      press.moved = true;
      const ray = rayAt(refs.current, e.clientX, e.clientY);
      const r = useShell.getState().read;
      if (!ray || !r) return;
      const d = faceDrag(press.face, press.hit, ray.origin, ray.dir, r.axes);
      if (!d) return;
      press.by = d.by;
      setPreview({ face: press.face, by: d.by });
    };
    const onUp = (e: PointerEvent) => {
      if (!press || e.button !== 0) return;
      const p = press;
      press = null;
      e.stopPropagation();
      setPreview(null);
      const r = useShell.getState().read;
      const st = r?.storeys[p.face.storey];
      if (p.moved && st && Math.abs(p.by) >= 0.001) void shellOp(pushOp(st, p.face.seg, p.by, e.shiftKey, null));
    };
    window.addEventListener('pointerdown', onDown, true);
    window.addEventListener('pointermove', onMove, true);
    window.addEventListener('pointerup', onUp, true);
    return () => {
      window.removeEventListener('pointerdown', onDown, true);
      window.removeEventListener('pointermove', onMove, true);
      window.removeEventListener('pointerup', onUp, true);
    };
  }, [on, step, canvas]);
  return null;
}
