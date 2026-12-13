/**
 * The centrelines Convert to MEP runs reads (ConvertRunsDialog), drawn in the 3D view while its dialog is open: green those
 * that convert, orange those to review. Kept apart from the dialog so the module loads the dialog only when it opens.
 */

import { useEffect, useState } from 'react';
import { create } from 'zustand';
import * as THREE from 'three';
import type { Overlay3DProps } from '../../platform/module';

export type Xyz = [number, number, number];
export type ConvertStatus = 'convert' | 'review' | 'keep';

/** The lines drawn: each segment read, from its start to its end. */
export const useConvertLines = create<{ lines: { a: Xyz; b: Xyz; status: ConvertStatus }[] }>(() => ({ lines: [] }));

const COLOURS: Record<ConvertStatus, number> = { convert: 0x27ae60, review: 0xe67e22, keep: 0x95a5a6 };

/** The centrelines read, drawn over the model while the dialog is open (taking no ray). */
export function ConvertRuns3D({ canvas, scene, invalidate }: Overlay3DProps) {
  const lines = useConvertLines((s) => s.lines);
  const [ready, setReady] = useState(false);
  useEffect(() => {
    if (ready) return undefined;
    let frame = 0;
    const look = () => { if (scene?.current) setReady(true); else frame = requestAnimationFrame(look); };
    look();
    return () => cancelAnimationFrame(frame);
  }, [scene, ready]);
  useEffect(() => {
    const s = scene?.current;
    if (!ready || !s || lines.length === 0) return undefined;
    const root = new THREE.Group();
    root.name = 'mep-convert-preview';
    for (const status of ['convert', 'review', 'keep'] as const) {
      const pts = lines.filter((l) => l.status === status).flatMap((l) => [...l.a, ...l.b]);
      if (pts.length === 0) continue;
      const g = new THREE.BufferGeometry();
      g.setAttribute('position', new THREE.Float32BufferAttribute(pts, 3));
      const m = new THREE.LineBasicMaterial({ color: COLOURS[status], depthTest: false, transparent: true });
      root.add(new THREE.LineSegments(g, m));
    }
    root.traverse((o) => { o.raycast = () => undefined; o.renderOrder = 10; });
    s.add(root);
    const host = canvas.current;
    if (host) host.dataset.convertLines = String(lines.length);
    invalidate?.current?.();
    return () => {
      s.remove(root);
      if (host) delete host.dataset.convertLines;
      root.traverse((o) => {
        const m = o as THREE.LineSegments;
        m.geometry?.dispose();
        (m.material as THREE.Material | undefined)?.dispose();
      });
      invalidate?.current?.();
    };
  }, [ready, canvas, scene, invalidate, lines]);
  return null;
}
