/**
 * What a notebook reference holds, lit in every 3D view and plan while its chip is hovered (decision 3504): its elements'
 * parts or faces as lines, its edge or face, its point. Drawn as the graphs' ghost is (modules/graphs/Ghost.tsx); nothing
 * in it takes the pointer.
 */

import { useEffect, useState } from 'react';
import * as THREE from 'three';
import type { Overlay3DProps, PlanOverlayProps } from '../../platform/module';
import { useRefHighlight, type RefHighlightState } from './refPick';

const COLOUR = 0x00a0b4;
const CSS = '#00a0b4';

function group(h: RefHighlightState): THREE.Group {
  const g = new THREE.Group();
  g.name = 'notebook-ref';
  const line = new THREE.LineBasicMaterial({ color: COLOUR, depthTest: false, transparent: true, opacity: 0.95 });
  for (const l of h.lines) {
    const pts = l.closed && l.points.length > 2 ? [...l.points, l.points[0]] : l.points;
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.Float32BufferAttribute(pts.flatMap((p) => [p[0] ?? 0, p[1] ?? 0, p[2] ?? 0]), 3));
    const obj = new THREE.Line(geo, line);
    obj.raycast = () => undefined;
    obj.renderOrder = 10;
    g.add(obj);
  }
  let dots: THREE.PointsMaterial | null = null;
  if (h.points.length) {
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.Float32BufferAttribute(h.points.flatMap((p) => [p[0] ?? 0, p[1] ?? 0, p[2] ?? 0]), 3));
    dots = new THREE.PointsMaterial({ color: COLOUR, size: 10, sizeAttenuation: false, depthTest: false });
    const obj = new THREE.Points(geo, dots);
    obj.raycast = () => undefined;
    obj.renderOrder = 10;
    g.add(obj);
  }
  g.userData.dispose = () => {
    g.traverse((o) => { if (o instanceof THREE.Line || o instanceof THREE.Points) o.geometry.dispose(); });
    line.dispose();
    dots?.dispose();
  };
  return g;
}

export function RefHighlight3D({ canvas, scene, invalidate }: Overlay3DProps) {
  const h = useRefHighlight();
  // The view makes its scene after its overlays first mount: wait for it.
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
    if (!ready || !s || (!h.lines.length && !h.points.length)) return;
    const g = group(h);
    s.add(g);
    const host = canvas.current;
    if (host) host.dataset.notebookRef = String(h.lines.length + h.points.length);
    invalidate?.current?.();
    return () => {
      s.remove(g);
      if (host) delete host.dataset.notebookRef;
      (g.userData.dispose as () => void)();
      invalidate?.current?.();
    };
  }, [ready, canvas, scene, invalidate, h]);
  return null;
}

export function RefHighlightPlan({ toScreen }: PlanOverlayProps) {
  const h = useRefHighlight();
  if (!h.lines.length && !h.points.length) return null;
  const path = (pts: number[][], closed: boolean) => {
    let d = '';
    for (const p of pts) { const s = toScreen({ x: p[0] ?? 0, y: p[1] ?? 0 }); d += `${d ? 'L' : 'M'}${s.x.toFixed(1)} ${s.y.toFixed(1)}`; }
    return closed ? `${d}Z` : d;
  };
  return (
    <g className="notebook-ref-plan" data-testid="notebook-ref-plan" data-count={h.lines.length + h.points.length} pointerEvents="none">
      {h.lines.map((l, i) => <path key={`l${i}`} d={path(l.points, l.closed)} fill="none" stroke={CSS} strokeWidth={2} />)}
      {h.points.map((p, i) => { const s = toScreen({ x: p[0] ?? 0, y: p[1] ?? 0 }); return <circle key={`p${i}`} cx={s.x} cy={s.y} r={4} fill={CSS} />; })}
    </g>
  );
}
