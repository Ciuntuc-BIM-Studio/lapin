/**
 * The shell's body in the 3D view while its edit mode is on (decision 3750; docs/plan-shell-volume.md §2.2, §2.6): each storey's
 * footprint drawn as a translucent band from its level to the next, outlined at the storeys' levels (where the body is cut), the
 * knives as vertical planes on their storeys, the storey being edited brighter. The built elements are the scope's faded ghosts
 * (ScopeBar), as in plan. In the Shape step (decision 3845) a façade face is pushed or pulled by dragging it: limited to its storey's band, through
 * the plan's own push (Shift: this storey and above); Alt-click splits a face where it is clicked, as in plan, and a part dragged
 * pushes only that part (decision 3774). How the body is cut (decision 3776): in the Shape step each storey's slice of the body
 * at its plan cut (where the footprint is read) is filled and outlined; in every step the knives are drawn on each storey's floor
 * and top, so the cells read as in plan, and in the Rooms step the cells are filled with their rooms' colours. A script's
 * `Shell.show()` opens this view and redraws it as the script edits the shell. Nothing is drawn outside edit mode, and the few
 * meshes it adds are rebuilt only when the draft changes, so the view of a large model is not slowed.
 */

import { useEffect, useRef, useState } from 'react';
import * as THREE from 'three';
import type { Overlay3DProps } from '../../../platform/module';
import { useScope } from '../../../platform/scope';
import { useUi } from '../../../app/store';
import { insideView, rayAt, type ViewRefs } from '../../../viewport/scene3d';
import { engine } from '../../../engine/session';
import { bodyFaces, cellRings, faceAtRay, faceDrag, facePart, knifePlanes, needsSource, partEnds, pushOp, ringTriangles, sourceMesh, splitFace, type BodyFace, type ShellSourceBody } from './edit';
import { outward, roomColour, type ShellRead, type StackStep } from './read';
import { shellOp, useShell } from './tool';

const BODY = 0xb98a5c, CURRENT = 0xe07b2a, KNIFE = 0x7a3e9d, PREVIEW = 0x2f7de1, CUT = 0xd0342c, SOURCE = 0x4f6478;

/** A face (or a part of it, from–to along its side) moved `by` along its outward normal: its two triangles. */
function quad(f: BodyFace, by = 0, part: [number, number] | null = null): number[] {
  const [nx, ny] = outward(f.seg);
  const [a, b] = part ? partEnds(f.seg, part) : [f.seg.a, f.seg.b];
  const [ax, ay] = [a[0] + nx * by, a[1] + ny * by], [bx, by2] = [b[0] + nx * by, b[1] + ny * by];
  return [ax, ay, f.z0, bx, by2, f.z0, bx, by2, f.z1, ax, ay, f.z0, bx, by2, f.z1, ax, ay, f.z1];
}

/** The body as objects of the scene: two translucent meshes (the other storeys, the current one), the cut outlines, the knives. */
export function bodyGroup(read: ShellRead, current: number, preview: { face: BodyFace; by: number; part?: [number, number] | null } | null, splits: Record<string, number[]> = {}, step: StackStep = 'shape', source: ShellSourceBody | null = null): THREE.Group {
  const group = new THREE.Group();
  group.name = 'shell-body';
  const mats: THREE.Material[] = [];
  const mesh = (pos: number[], color: number, opacity: number, colors?: number[]) => {
    if (pos.length === 0) return;
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
    if (colors) g.setAttribute('color', new THREE.Float32BufferAttribute(colors, 3));
    const m = new THREE.MeshBasicMaterial({ color: colors ? 0xffffff : color, vertexColors: !!colors, transparent: true, opacity, depthWrite: false, side: THREE.DoubleSide });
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
  if (preview) mesh(quad(preview.face, preview.by, preview.part ?? null), PREVIEW, 0.45);
  // The Body step: the source solid before it is cut, as the engine builds the part (its sloped tops whole), the slices inside it.
  const src = step === 'shape' ? sourceMesh(source) : null;
  if (src && src.indices.length > 0) {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(src.positions, 3));
    g.setIndex(src.indices);
    const m = new THREE.MeshBasicMaterial({ color: SOURCE, transparent: true, opacity: 0.1, depthWrite: false, side: THREE.DoubleSide });
    mats.push(m);
    const o = new THREE.Mesh(g, m);
    o.name = 'shell-source';
    o.raycast = () => undefined;
    o.renderOrder = 3;
    group.add(o);
  }
  // The Body step: each storey's slice of the body at its plan cut, where its footprint is read (before the storey's own edits).
  if (step === 'shape') mesh(read.storeys.flatMap((s) => ringTriangles(s.base, s.cut)), CUT, 0.22);
  // The Rooms step: each cell on its storey's floor in its room's colour (cells given no room are left out).
  if (step === 'rooms') {
    const pos: number[] = [], col: number[] = [];
    const kinds = new Map((read.programme ?? []).map((p) => [p.id, p.kind]));
    const c3 = new THREE.Color();
    for (const s of read.storeys) for (const c of s.cells ?? []) {
      if (!c.space || c.void) continue;
      const tri = ringTriangles(cellRings(c), s.elevation + 0.02);
      c3.setStyle(roomColour(c.space, kinds.get(c.space) ?? 'room'));
      pos.push(...tri);
      for (let i = 0; i < tri.length; i += 3) col.push(c3.r, c3.g, c3.b);
    }
    mesh(pos, 0xffffff, 0.55, col);
  }
  // The outlines at the storeys' levels: each footprint at its floor and at its top (its storey's band).
  const lines: number[] = [];
  read.storeys.forEach((s) => {
    for (const seg of s.segments) {
      for (const z of [s.elevation, s.elevation + s.height]) lines.push(seg.a[0], seg.a[1], z, seg.b[0], seg.b[1], z);
      // Where the side is split (Alt-click, in plan or here: decision 3774), a vertical line up its face.
      for (const at of splits[`${s.storeyId}:${seg.id}`] ?? []) {
        const [p] = partEnds(seg, [at, at]);
        lines.push(p[0], p[1], s.elevation, p[0], p[1], s.elevation + s.height);
      }
    }
  });
  const segments = (pos: number[], color: number, opacity: number) => {
    if (pos.length === 0) return;
    const lg = new THREE.BufferGeometry();
    lg.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
    const lm = new THREE.LineBasicMaterial({ color, transparent: true, opacity });
    mats.push(lm);
    const ls = new THREE.LineSegments(lg, lm);
    ls.raycast = () => undefined;
    ls.renderOrder = 5;
    group.add(ls);
  };
  segments(lines, BODY, 0.9);
  if (src) segments(src.edges, SOURCE, 0.85);
  // The knives on each storey's floor and top: with the footprint's outlines, the cells' edges as the plan draws them.
  segments(knifePlanes(read).flatMap((k) => [k.z0, k.z1].flatMap((z) => [k.a[0], k.a[1], z, k.b[0], k.b[1], z])), KNIFE, 0.8);
  // The Body step: the slice's outline at each storey's plan cut.
  if (step === 'shape') segments(read.storeys.flatMap((s) => s.base.flatMap((r) => r.points.flatMap((p, i) => {
    const q = r.points[(i + 1) % r.points.length]!;
    return [p[0], p[1], s.cut, q[0], q[1], s.cut];
  }))), CUT, 0.95);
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
  const splits = useShell((s) => s.splits);
  const [preview, setPreview] = useState<{ face: BodyFace; by: number; part: [number, number] | null } | null>(null);
  // The source solid (decision 3785): asked for when the read's key names another body than the one held, never outside edit mode.
  const bodyKey = read?.bodyKey ?? null;
  const [source, setSource] = useState<ShellSourceBody | null>(null);
  useEffect(() => {
    if (!on || !bodyKey) { setSource(null); return; }
    if (!needsSource(on, bodyKey, source?.key)) return;
    let live = true;
    const { shellId, spec } = useShell.getState();
    engine.call<ShellSourceBody>('doc.query', { name: 'architecture.shellBody', args: spec ? { id: shellId, spec } : { id: shellId } })
      .then((b) => { if (live && b.key === useShell.getState().read?.bodyKey) setSource(b); })
      .catch(() => { if (live) setSource(null); });
    return () => { live = false; };
  }, [on, bodyKey, source?.key]);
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
    const group = bodyGroup(read, current, preview, splits, step, source);
    s.add(group);
    const host = canvas.current;
    // For the guide's scenes: how many faces the body shows.
    if (host) {
      host.dataset.shellBody = String(bodyFaces(read).length); host.dataset.shellStep = step;
      host.dataset.shellSource = step === 'shape' ? String(sourceMesh(source).indices.length / 3) : '0';
    }
    invalidate?.current?.();
    return () => {
      s.remove(group);
      if (host) { delete host.dataset.shellBody; delete host.dataset.shellStep; delete host.dataset.shellSource; }
      (group.userData.dispose as () => void)();
      invalidate?.current?.();
    };
  }, [on, ready, scene, canvas, invalidate, read, current, preview, splits, step, source]);

  // The Body step: a façade face pressed is dragged along its normal, on its storey's band.
  const refs = useRef<ViewRefs>({ camera, canvas, scene: scene ?? { current: null } });
  refs.current = { camera, canvas, scene: scene ?? { current: null } };
  useEffect(() => {
    if (!on || step !== 'shape') return;
    let press: { face: BodyFace; hit: { x: number; y: number; z: number }; x: number; y: number; moved: boolean; by: number; part: [number, number] | null } | null = null;
    const onDown = (e: PointerEvent) => {
      if (e.button !== 0 || !insideView(canvas.current, e.clientX, e.clientY) || useUi.getState().tool) return;
      if ((e.target as Element | null)?.closest?.('input, button, select, textarea, .scope-bar')) return;
      const r = useShell.getState().read;
      const ray = rayAt(refs.current, e.clientX, e.clientY);
      if (!r || !ray) return;
      const hit = faceAtRay(bodyFaces(r), ray.origin, ray.dir);
      if (!hit) return;
      e.stopPropagation(); e.preventDefault();
      const storeyId = r.storeys[hit.face.storey]?.storeyId ?? '';
      const st = useShell.getState();
      // Alt: the face split where it was clicked, as Alt-click splits a side in plan (decision 3774); a part is then pushed alone.
      if (e.altKey) {
        const next = splitFace(hit.face, storeyId, st.splits, hit.point, r.axes);
        if (next) useShell.setState({ splits: next, storey: hit.face.storey, selected: hit.face.seg.id, part: null, knife: null, message: null });
        return;
      }
      const part = facePart(hit.face, storeyId, st.splits, hit.point);
      press = { face: hit.face, hit: hit.point, x: e.clientX, y: e.clientY, moved: false, by: 0, part };
      useShell.setState({ storey: hit.face.storey, selected: hit.face.seg.id, part, knife: null, message: null });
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
      setPreview({ face: press.face, by: d.by, part: press.part });
    };
    const onUp = (e: PointerEvent) => {
      if (!press || e.button !== 0) return;
      const p = press;
      press = null;
      e.stopPropagation();
      setPreview(null);
      const r = useShell.getState().read;
      const st = r?.storeys[p.face.storey];
      if (p.moved && st && Math.abs(p.by) >= 0.001) void shellOp(pushOp(st, p.face.seg, p.by, e.shiftKey, p.part));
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
