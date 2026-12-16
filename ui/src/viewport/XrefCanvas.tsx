/**
 * The linked DXFs of the plan's level (File → Link DXF…, decision 2400), drawn on a canvas under the plan's own drawing:
 * the tiles the view shows, at the detail its zoom needs, asked for as the view moves and kept. Never picked; snapped to
 * through `xrefShapesNear`. Asked again when a link changes or the window comes back to the front (its file may have
 * been saved again by the CAD program).
 */

import { useEffect, useMemo, useRef } from 'react';
import { useSession } from '../engine/session';
import { debounce, drawXrefs, fetchTiles, refreshXrefs, useXrefs, type Box, type ScreenMap, type XrefIndex } from './xrefs';

const EMPTY: XrefIndex[] = [];

/** The level's linked DXFs as the engine last said, asked again when their links change. */
export function useLevelXrefs(storeyId: string | null): XrefIndex[] {
  const nodes = useSession((s) => s.nodes);
  // The links of the level, as a key: a change to one (placed, layers off, hidden) asks again.
  const key = useMemo(() => {
    if (!storeyId) return '';
    const parts: string[] = [];
    for (const n of nodes.values()) if (n.type === 'LapinLink' && n.props.kind === 'xref' && n.props.storeyId === storeyId) parts.push(`${n.id}:${JSON.stringify(n.props)}`);
    return parts.join('|');
  }, [nodes, storeyId]);
  useEffect(() => {
    if (!storeyId) return;
    if (!key) { useXrefs.setState((s) => (s.byStorey[storeyId]?.length ? { byStorey: { ...s.byStorey, [storeyId]: [] } } : s)); return; }
    void refreshXrefs(storeyId);
    // Back to the front: the file may have changed (a new version means new tiles).
    const again = () => void refreshXrefs(storeyId);
    window.addEventListener('focus', again);
    return () => window.removeEventListener('focus', again);
  }, [key, storeyId]);
  return useXrefs((s) => (storeyId && key ? s.byStorey[storeyId] ?? EMPTY : EMPTY));
}

/** The plan's map to the screen (PlanView's toScreen): turned by `rot`, `scale` px a metre, y up. */
export function screenMap(view: { cx: number; cy: number; scale: number }, size: { w: number; h: number }, rot: number, dpr = 1): ScreenMap {
  const s = view.scale * dpr, cos = Math.cos(rot), sin = Math.sin(rot);
  return {
    a: s * cos, c: -s * sin, e: (size.w / 2) * dpr - s * (cos * view.cx - sin * view.cy),
    b: -s * sin, d: -s * cos, f: (size.h / 2) * dpr + s * (sin * view.cx + cos * view.cy),
  };
}

/** The plan's box the screen shows (a turned plan's screen, its corners taken), in the plan's coordinates. */
export function shownBox(view: { cx: number; cy: number; scale: number }, size: { w: number; h: number }, rot: number): Box {
  const hw = size.w / 2 / view.scale, hh = size.h / 2 / view.scale;
  const cos = Math.cos(-rot), sin = Math.sin(-rot);
  const xs: number[] = [], ys: number[] = [];
  for (const [x, y] of [[-hw, -hh], [hw, -hh], [hw, hh], [-hw, hh]]) { xs.push(view.cx + x * cos - y * sin); ys.push(view.cy + x * sin + y * cos); }
  return [Math.min(...xs), Math.min(...ys), Math.max(...xs), Math.max(...ys)];
}

export function XrefCanvas({ links, view, size, rot, onDark, opacityOf }: { links: XrefIndex[]; view: { cx: number; cy: number; scale: number }; size: { w: number; h: number }; rot: number; onDark: boolean; /** A plan's own opacity for a link (forum topic 270); 1 by default. */ opacityOf?: (id: string) => number }) {
  const ref = useRef<HTMLCanvasElement>(null);
  const tick = useXrefs((s) => s.tick);
  const fetchSoon = useMemo(() => debounce((ls: XrefIndex[], box: Box, scale: number) => { for (const x of ls) void fetchTiles(x, box, scale); }, 60), []);
  const box = shownBox(view, size, rot);
  // The tiles the view shows, asked for once it rests a moment.
  useEffect(() => { if (links.length && size.w > 0) fetchSoon(links, box, view.scale); }, [links, view.cx, view.cy, view.scale, size.w, size.h, rot]); // eslint-disable-line react-hooks/exhaustive-deps
  // Drawn on the next frame after anything it shows changed.
  useEffect(() => {
    const canvas = ref.current;
    if (!canvas || size.w <= 0) return;
    const id = requestAnimationFrame(() => {
      const dpr = window.devicePixelRatio || 1;
      const w = Math.round(size.w * dpr), h = Math.round(size.h * dpr);
      if (canvas.width !== w) canvas.width = w;
      if (canvas.height !== h) canvas.height = h;
      const ctx = canvas.getContext('2d');
      if (!ctx) return;
      ctx.setTransform(1, 0, 0, 1, 0, 0);
      ctx.clearRect(0, 0, w, h);
      const t0 = performance.now();
      // Each link with its plan's opacity (forum topic 270): drawn one by one when any is not fully opaque.
      const map = screenMap(view, size, rot, dpr);
      const drawn = opacityOf && links.some((x) => opacityOf(x.id) < 1)
        ? links.map((x) => drawXrefs(ctx, [x], box, map, view.scale * dpr, onDark, opacityOf(x.id))).reduce((a, b) => ({ segments: a.segments + b.segments, texts: a.texts + b.texts, fills: a.fills + b.fills, tiles: a.tiles + b.tiles }), { segments: 0, texts: 0, fills: 0, tiles: 0 })
        : drawXrefs(ctx, links, box, map, view.scale * dpr, onDark);
      canvas.dataset.segments = String(drawn.segments);
      canvas.dataset.ms = (performance.now() - t0).toFixed(1);
    });
    return () => cancelAnimationFrame(id);
  }, [links, view, size, rot, onDark, tick, opacityOf]); // eslint-disable-line react-hooks/exhaustive-deps
  if (!links.length) return null;
  return (
    <foreignObject x={0} y={0} width={size.w} height={size.h} pointerEvents="none" className="plan-xrefs" aria-label="Linked DXF">
      <canvas ref={ref} data-testid="plan-xrefs" style={{ width: size.w, height: size.h, display: 'block', pointerEvents: 'none' }} />
    </foreignObject>
  );
}
