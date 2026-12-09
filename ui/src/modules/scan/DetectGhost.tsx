/**
 * The candidates' ghosts (docs/plan-scan-to-bim.md, S1, S2 and S4), drawn from what `scan.preview` returned, on screen only and
 * never printed: over the plan's slice (the outline and the axis of a wall, the outline of a slab, a door's, window's or
 * opening's rectangle across its wall drawn over the wall, a column's section, a beam's, duct's or pipe's band, a stair's
 * flight with its treads; accepted ones faded; the row clicked highlighted) and in the 3D view (translucent prisms in the
 * scene, an opening's box through its wall, a pipe's tube along its axis, a stair's treads as steps, taking no ray).
 */

import { useEffect, useState } from 'react';
import * as THREE from 'three';
import type { Overlay3DProps, PlanOverlayProps } from '../../platform/module';
import { isOpening, isRun, onStorey, outlinePath, prismTriangles, previewAxis, previewPolyline, previewZ, useDetect, type PreviewItem } from './detect';

const GHOST = '#2f7fd6';
/** Doors, windows and openings: drawn over their walls in a colour of their own. */
const OPENING = '#8e44c9';
const FOCUS = '#f08a1c';
const DONE = '#2e9e5b';
/** Columns, beams, stairs; pipes and ducts. */
const MEMBER = '#c0392b';
const RUN = '#16a085';

const colourOf = (p: PreviewItem) => (isOpening(p.kind) ? OPENING : isRun(p.kind) ? RUN : p.kind === 'wall' || p.kind === 'slab' ? GHOST : MEMBER);

/** The ghosts over the plan's slice: the candidates suggested for this plan's storey. */
export function DetectPlan({ toScreen, view }: PlanOverlayProps) {
  const open = useDetect((s) => s.candidates.length > 0);
  const previews = useDetect((s) => s.previews);
  const candidates = useDetect((s) => s.candidates);
  const focus = useDetect((s) => s.focus);
  const ticked = useDetect((s) => s.ticked);
  if (!open) return null;
  const byId = new Map(candidates.map((c) => [c.id, c]));
  // The openings last, over their walls.
  const items = Object.values(previews).filter((p) => onStorey(byId.get(p.id), view.storeyId))
    .sort((a, b) => Number(isOpening(a.kind)) - Number(isOpening(b.kind)));
  if (items.length === 0) return null;
  return (
    <g className="scan-ghosts-plan" data-testid="scan-ghosts-plan" data-count={items.length} data-no-print>
      {items.map((p) => {
        const accepted = !!p.accepted;
        const on = focus === p.id;
        const colour = on ? FOCUS : accepted ? DONE : colourOf(p);
        const d = outlinePath(p, toScreen);
        const axis = previewAxis(p);
        const opacity = accepted ? 0.35 : ticked[p.id] === false ? 0.55 : 1;
        return (
          <g key={p.id} data-scan-ghost={p.id} data-kind={p.kind} data-accepted={accepted ? '1' : '0'} data-focus={on ? '1' : '0'} opacity={opacity}>
            {d && <path d={d} fill={colour} fillOpacity={on ? 0.35 : isOpening(p.kind) ? 0.3 : 0.16} stroke={colour} strokeWidth={on ? 2.2 : 1.2} strokeDasharray={p.kind === 'slab' ? '6 3' : undefined} />}
            {p.treads?.map((t, i) => {
              const d2 = outlinePath({ ...p, outline: t.outline }, toScreen);
              return d2 ? <path key={i} d={d2} fill="none" stroke={colour} strokeWidth={0.8} /> : null;
            })}
            {axis && (() => {
              const a = toScreen(axis[0]), b = toScreen(axis[1]);
              return <line x1={a.x} y1={a.y} x2={b.x} y2={b.y} stroke={colour} strokeWidth={1} strokeDasharray="3 3" />;
            })()}
          </g>
        );
      })}
    </g>
  );
}

/** One preview item as a ghost mesh group (faces and edges), in model coordinates; null without outline or heights. */
export function ghostObject(p: PreviewItem, colour: string, opacity: number): THREE.Object3D | null {
  if (p.axis?.length === 2 && p.radius) return tubeObject(p, colour, opacity);
  if (p.treads?.length && p.base != null) return stepsObject(p, colour, opacity);
  const z = previewZ(p);
  const pts = previewPolyline(p);
  if (!z || pts.length < 3) return null;
  const tris = prismTriangles(pts, z[0], z[1]);
  if (tris.length === 0) return null;
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.BufferAttribute(new Float32Array(tris), 3));
  const mesh = new THREE.Mesh(geometry, new THREE.MeshBasicMaterial({ color: colour, transparent: true, opacity, depthWrite: false, side: THREE.DoubleSide }));
  const edges = new THREE.LineSegments(new THREE.EdgesGeometry(geometry, 20), new THREE.LineBasicMaterial({ color: colour, transparent: true, opacity: Math.min(1, opacity * 3) }));
  const group = new THREE.Group();
  group.add(mesh, edges);
  group.traverse((o) => { o.raycast = () => undefined; o.frustumCulled = false; o.renderOrder = 4; });
  group.name = `scan-ghost-${p.id}`;
  return group;
}

function finish(group: THREE.Group, p: PreviewItem): THREE.Group {
  group.traverse((o) => { o.raycast = () => undefined; o.frustumCulled = false; o.renderOrder = 4; });
  group.name = `scan-ghost-${p.id}`;
  return group;
}

const ghostMaterial = (colour: string, opacity: number) => new THREE.MeshBasicMaterial({ color: colour, transparent: true, opacity, depthWrite: false, side: THREE.DoubleSide });

/** A pipe's ghost: a tube along its axis at its radius. */
function tubeObject(p: PreviewItem, colour: string, opacity: number): THREE.Object3D | null {
  const [a, b] = p.axis!;
  const from = new THREE.Vector3(a![0], a![1], a![2]);
  const to = new THREE.Vector3(b![0], b![1], b![2]);
  const length = from.distanceTo(to);
  if (!(length > 1e-6)) return null;
  const geometry = new THREE.CylinderGeometry(p.radius!, p.radius!, length, 16, 1, false);
  const mesh = new THREE.Mesh(geometry, ghostMaterial(colour, opacity));
  // A cylinder stands along y: turned onto the axis, set at its middle.
  mesh.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), to.clone().sub(from).normalize());
  mesh.position.copy(from.clone().add(to).multiplyScalar(0.5));
  const group = new THREE.Group();
  group.add(mesh);
  return finish(group, p);
}

/** A stair's ghost: each tread a step from the stair's base up to its height. */
function stepsObject(p: PreviewItem, colour: string, opacity: number): THREE.Object3D | null {
  const tris: number[] = [];
  for (const t of p.treads!) {
    const pts = previewPolyline({ ...p, outline: t.outline });
    tris.push(...prismTriangles(pts, Math.max(p.base!, t.z - 0.05), t.z));
  }
  if (tris.length === 0) return null;
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.BufferAttribute(new Float32Array(tris), 3));
  const group = new THREE.Group();
  group.add(new THREE.Mesh(geometry, ghostMaterial(colour, opacity)));
  group.add(new THREE.LineSegments(new THREE.EdgesGeometry(geometry, 20), new THREE.LineBasicMaterial({ color: colour, transparent: true, opacity: Math.min(1, opacity * 3) })));
  return finish(group, p);
}

/** The ghosts in the 3D scene, rebuilt when the previews, the highlight or the ticks change. */
export function Detect3D({ canvas, scene, invalidate }: Overlay3DProps) {
  const previews = useDetect((s) => s.previews);
  const focus = useDetect((s) => s.focus);
  const [ready, setReady] = useState(false);
  useEffect(() => {
    if (ready) return;
    let frame = 0;
    const look = () => { if (scene?.current) setReady(true); else frame = requestAnimationFrame(look); };
    look();
    return () => cancelAnimationFrame(frame);
  }, [scene, ready]);
  useEffect(() => {
    const s = scene?.current;
    const items = Object.values(previews);
    if (!ready || !s || items.length === 0) return;
    const root = new THREE.Group();
    root.name = 'scan-ghosts';
    let n = 0;
    for (const p of items) {
      const on = focus === p.id;
      const o = ghostObject(p, on ? FOCUS : p.accepted ? DONE : colourOf(p), on ? 0.45 : p.accepted ? 0.1 : p.kind === 'wall' || p.kind === 'slab' ? 0.2 : 0.35);
      if (o) { root.add(o); n++; }
    }
    s.add(root);
    const host = canvas.current;
    if (host) host.dataset.scanGhosts = String(n);
    invalidate?.current?.();
    return () => {
      s.remove(root);
      if (host) delete host.dataset.scanGhosts;
      root.traverse((o) => {
        const m = o as THREE.Mesh;
        m.geometry?.dispose();
        const mat = m.material as THREE.Material | undefined;
        mat?.dispose();
      });
      invalidate?.current?.();
    };
  }, [ready, canvas, scene, invalidate, previews, focus]);
  return null;
}
