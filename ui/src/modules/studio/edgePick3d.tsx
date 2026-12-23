/**
 * SWEEP's Edges in the 3D view (forum topic 613, benlungu): the edge the click would take lit under the cursor, as the engine finds
 * it (`studio.edgeAt`: the edge of the face under the cursor nearest it), and the edges picked so far drawn strong in the selection's
 * colour, numbered, while the edges are picked and while the profile is picked after them. The step (partSolidCommands.ts) says
 * what it picked; this draws it.
 */
import { useEffect } from 'react';
import { create } from 'zustand';
import type { Overlay3DProps } from '../../platform/module';
import { query } from '../../engine/session';
import { useCad } from '../../viewport/cad/session';
import { useCameraWhile, type Vec3 } from '../../viewport/camera';
import { hitAt, insideView, projector, rayAt } from '../../viewport/scene3d';
import { preselectionColour, selectionColour, useHighlight } from '../../app/highlight';

export interface EdgeSeg { a: Vec3; b: Vec3 }

interface EdgePickState {
  /** Edges are being picked: the one under the cursor is looked for. */
  hovering: boolean;
  hover: EdgeSeg | null;
  picked: EdgeSeg[];
}

const idle: EdgePickState = { hovering: false, hover: null, picked: [] };
export const useEdgePick = create<EdgePickState>(() => idle);

const v3 = (a: unknown): Vec3 | null => (Array.isArray(a) && a.length >= 3 ? { x: Number(a[0]), y: Number(a[1]), z: Number(a[2]) } : null);

/** An edge as `studio.edgeAt` gives it ({a, b, …}), or null. */
export function edgeSeg(found: unknown): EdgeSeg | null {
  const o = found as { a?: unknown; b?: unknown } | null;
  const a = v3(o?.a), b = v3(o?.b);
  return a && b ? { a, b } : null;
}

export const beginEdgePick = (): void => useEdgePick.setState({ ...idle, hovering: true });
export const endEdgePick = (): void => useEdgePick.setState(idle);

export function EdgePick3D({ camera, canvas, scene }: Overlay3DProps) {
  const st = useEdgePick();
  const running = useCad((s) => !!s.step);
  const shown = st.hovering || st.picked.length > 0;
  useCameraWhile(shown);
  useHighlight();
  // The command ended (done, Esc, another one): nothing more to draw.
  useEffect(() => { if (!running && shown) endEdgePick(); }, [running, shown]);
  useEffect(() => {
    if (!st.hovering) return;
    const refs = { camera, canvas, scene: scene ?? { current: null } };
    let frame = 0, asked = 0, key = '';
    let at: { x: number; y: number } | null = null;
    const look = () => {
      frame = 0;
      if (!at) return;
      const ray = rayAt(refs, at.x, at.y);
      const hit = ray ? hitAt(refs.scene.current, ray) : null;
      if (!hit?.normal) { key = ''; if (useEdgePick.getState().hover) useEdgePick.setState({ hover: null }); return; }
      // Asked again only when the cursor has moved on the face by a few millimetres.
      const k = `${hit.nodeId}|${[hit.point.x, hit.point.y, hit.point.z].map((x) => x.toFixed(3)).join(',')}`;
      if (k === key) return;
      key = k;
      const n = ++asked;
      void query('studio.edgeAt', { id: hit.nodeId, point: [hit.point.x, hit.point.y, hit.point.z], normal: [hit.normal.x, hit.normal.y, hit.normal.z] })
        .then((found) => { if (n === asked && useEdgePick.getState().hovering) useEdgePick.setState({ hover: edgeSeg(found) }); })
        .catch(() => undefined);
    };
    const onMove = (e: PointerEvent) => {
      if (e.buttons !== 0 || !insideView(canvas.current, e.clientX, e.clientY)) return;
      at = { x: e.clientX, y: e.clientY };
      if (!frame) frame = requestAnimationFrame(look);
    };
    window.addEventListener('pointermove', onMove, true);
    return () => { cancelAnimationFrame(frame); window.removeEventListener('pointermove', onMove, true); };
  }, [st.hovering, camera, canvas, scene]);
  if (!shown) return null;
  const project = projector({ camera, canvas, scene: scene ?? { current: null } });
  const line = (s: EdgeSeg) => { const p = project(s.a), q = project(s.b); return p && q ? { p, q } : null; };
  const sel = selectionColour(), pre = preselectionColour();
  const hover = st.hover && st.hovering ? line(st.hover) : null;
  return (
    <svg className="grip-overlay" data-studio="edge-pick" style={{ pointerEvents: 'none' }}>
      {st.picked.map((s, i) => {
        const l = line(s);
        if (!l) return null;
        return (
          <g key={i} data-edge-picked={i + 1}>
            <line x1={l.p.x} y1={l.p.y} x2={l.q.x} y2={l.q.y} stroke="#fff" strokeWidth={8} strokeLinecap="round" opacity={0.85} />
            <line x1={l.p.x} y1={l.p.y} x2={l.q.x} y2={l.q.y} stroke={sel} strokeWidth={5} strokeLinecap="round" />
            <text x={(l.p.x + l.q.x) / 2 + 6} y={(l.p.y + l.q.y) / 2 - 6} fill={sel} stroke="#fff" strokeWidth={3} paintOrder="stroke" fontSize={12} fontWeight={700}>{i + 1}</text>
          </g>
        );
      })}
      {hover && <line data-edge-hover x1={hover.p.x} y1={hover.p.y} x2={hover.q.x} y2={hover.q.y} stroke={pre} strokeWidth={4} strokeLinecap="round" strokeDasharray="10 5" />}
    </svg>
  );
}
