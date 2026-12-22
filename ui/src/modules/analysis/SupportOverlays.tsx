/** The support symbols on the views: placed supports solid, derived supports hollow with their source; clicking one selects it (a derived one selects its physical support). A view whose Visibility / Graphics hides the Supports annotation category draws none (decision 4302); the Support tool's snap markers and axes stay, so the tool still works there. Only the screen shows them: drawings, sheets and the PDF carry no support symbol. The Support tool shows every analysis node as a snap marker and each beam's axis (a support may stand anywhere along it). */

import * as THREE from 'three';
import { useUi, select } from '../../app/store';
import { usePaneField } from '../../app/pane';
import { useSession } from '../../engine/session';
import type { DrawingOverlayProps, PlanOverlayProps } from '../../platform/module';
import { useCameraWhile } from '../../viewport/camera';
import { useClip3d } from '../../viewport/section3d';
import { clipAxis, clipToPlanes } from './axisClip';
import { drawingAxisRuns, drawingPointsOf, isSupportTool, useShownBars, useSupportsData, useSupportsDrawn, visibleOnStorey } from './nodeSupports';
import { SupportGlyph } from './SupportGlyphs';

/** Where the Support tool also snaps: along a beam's axis, between its nodes (the analysis cuts the bar there). */
const AXIS = { fill: 'none', stroke: '#0b7285', strokeWidth: 1.5, strokeOpacity: 0.55, strokeDasharray: '5 4' } as const;
/** A column is a point in a plan: nothing to draw along. */
const isPoint = (b: { points: number[][] }) => b.points.every((p) => Math.hypot(p[0]! - b.points[0]![0]!, p[1]! - b.points[0]![1]!) < 1e-6);

const pick = (id: string | null | undefined) => { if (id && useSession.getState().nodes.has(id)) select(id); };

export function Supports3D({ camera, canvas }: { camera: React.RefObject<THREE.Camera | null>; canvas: React.RefObject<HTMLElement | null> }) {
  // The 3D view's Visibility / Graphics (its Supports annotation category) hides them over the toggle (decision 4302).
  const show = useSupportsDrawn(usePaneField('view3dId') ?? '3d');
  const tool = useUi((s) => isSupportTool(s.tool));
  const data = useSupportsData(show || tool);
  // Drawn again as the camera moves only while it shows something (forum topic 391, decision 4250: idle, each overlay was drawn
  // again on every moving frame, garbage the collector paused panning for).
  useCameraWhile(!!data && ((show && data.supports.length + data.derived.length > 0) || tool));
  const bars = useShownBars(data?.bars);
  const planes = useClip3d((s) => s.planes);
  const cam = camera.current, rect = canvas.current?.getBoundingClientRect();
  if (!data || (!show && !tool) || !cam || !rect) return null;
  cam.updateMatrixWorld();
  const viewProjection = new THREE.Matrix4().multiplyMatrices(cam.projectionMatrix, cam.matrixWorldInverse).elements;
  const project = (p: number[]): { x: number; y: number } | null => {
    const v = new THREE.Vector3(p[0]!, p[1]!, p[2]!).project(cam);
    return v.z > 1 || v.z < -1 ? null : { x: ((v.x + 1) / 2) * rect.width, y: ((1 - v.y) / 2) * rect.height };
  };
  return (
    <svg className="grip-overlay analysis-overlay support-overlay" data-testid="supports-overlay" data-supports={show ? data.supports.length + data.derived.length : 0} style={{ pointerEvents: 'none' }}>
      {show && data.derived.map((d) => {
        const p = project(d.at);
        return p ? <SupportGlyph key={d.node} kind={d.kind} x={p.x} y={p.y} placed={false} label={d.name} onSelect={d.hostId ? () => pick(d.hostId) : undefined} /> : null;
      })}
      {show && data.supports.map((s) => {
        const p = project(s.nodeAt ?? s.at);
        return p ? <SupportGlyph key={s.id} kind={s.kind} x={p.x} y={p.y} placed label={s.detached || s.conflict ? `${s.name} !` : s.name} onSelect={() => pick(s.id)} /> : null;
      })}
      {tool && bars.flatMap((b, n) => clipToPlanes(b.points, planes).flatMap((part) => clipAxis(part, viewProjection)).map((run, i) => (
        <polyline key={`axis-${n}-${i}`} className="support-axis" points={run.map(([x, y]) => `${(((x + 1) / 2) * rect.width).toFixed(1)},${(((1 - y) / 2) * rect.height).toFixed(1)}`).join(' ')} {...AXIS} />
      )))}
      {tool && data.nodes.map((n) => {
        const p = project(n.at);
        return p ? <circle key={`snap-${n.node}`} cx={p.x.toFixed(1)} cy={p.y.toFixed(1)} r={4} fill="var(--bg)" stroke="#0b7285" strokeWidth={1.5} pointerEvents={show ? 'all' : undefined} /> : null;
      })}
    </svg>
  );
}

export function SupportNodesPlan({ toScreen, view }: PlanOverlayProps) {
  const show = useSupportsDrawn(view.id);
  const tool = useUi((s) => isSupportTool(s.tool));
  const data = useSupportsData(show || tool);
  const bars = useShownBars(data?.bars);
  if (!data || (!show && !tool)) return null;
  const here = (storeyId: string | null | undefined) => visibleOnStorey(storeyId, view.storeyId);
  return (
    <g className="analysis-support-plan" data-testid="supports-plan" data-supports={show ? data.supports.length + data.derived.length : 0}>
      {show && data.derived.filter((d) => here(d.storeyId)).map((d) => {
        const p = toScreen({ x: d.at[0]!, y: d.at[1]! });
        return <SupportGlyph key={d.node} kind={d.kind} x={p.x} y={p.y} placed={false} label={d.name} onSelect={d.hostId ? () => pick(d.hostId) : undefined} />;
      })}
      {show && data.supports.filter((s) => here(s.storeyId)).map((s) => {
        const at = s.nodeAt ?? s.at;
        const p = toScreen({ x: at[0]!, y: at[1]! });
        return <SupportGlyph key={s.id} kind={s.kind} x={p.x} y={p.y} placed label={s.detached || s.conflict ? `${s.name} !` : s.name} onSelect={() => pick(s.id)} />;
      })}
      {tool && bars.filter((b) => here(b.storeyId) && !isPoint(b)).map((b, n) => (
        <polyline key={`axis-${n}`} className="support-axis" points={b.points.map((q) => { const p = toScreen({ x: q[0]!, y: q[1]! }); return `${p.x.toFixed(1)},${p.y.toFixed(1)}`; }).join(' ')} {...AXIS} />
      ))}
      {tool && data.nodes.filter((n) => here(n.storeyId)).map((n) => {
        const p = toScreen({ x: n.at[0]!, y: n.at[1]! });
        return <circle key={`snap-${n.node}`} cx={p.x.toFixed(1)} cy={p.y.toFixed(1)} r={4} fill="var(--bg)" stroke="#0b7285" strokeWidth={1.5} />;
      })}
    </g>
  );
}

export function SupportNodesDrawing({ toScreen, drawing, view: { id: viewId } }: DrawingOverlayProps) {
  const show = useSupportsDrawn(viewId);
  const tool = useUi((s) => isSupportTool(s.tool));
  const data = useSupportsData(show || tool);
  const bars = useShownBars(data?.bars);
  const view = drawing;
  if (!data || (!show && !tool) || !view || (!view.frame && !view.frames?.length)) return null;
  const placedNodes = show ? data.supports.flatMap((s) => drawingPointsOf(view, s.nodeAt ?? s.at)) : [];
  const derivedNodes = show ? data.derived.flatMap((d) => drawingPointsOf(view, d.at)) : [];
  return (
    <g className="analysis-support-drawing" data-testid="supports-drawing" data-supports={placedNodes.length + derivedNodes.length}>
      {show && data.derived.flatMap((d) => drawingPointsOf(view, d.at).map((q, i) => {
        const p = toScreen(q);
        return <SupportGlyph key={`${d.node}-${i}`} kind={d.kind} x={p.x} y={p.y} placed={false} label={d.name} onSelect={d.hostId ? () => pick(d.hostId) : undefined} />;
      }))}
      {show && data.supports.flatMap((s) => drawingPointsOf(view, s.nodeAt ?? s.at).map((q, i) => {
        const p = toScreen(q);
        return <SupportGlyph key={`${s.id}-${i}`} kind={s.kind} x={p.x} y={p.y} placed label={s.detached || s.conflict ? `${s.name} !` : s.name} onSelect={() => pick(s.id)} />;
      }))}
      {tool && bars.flatMap((b, n) => drawingAxisRuns(view, b.points).map((run, i) => (
        <polyline key={`axis-${n}-${i}`} className="support-axis" points={run.map((q) => { const p = toScreen(q); return `${p.x.toFixed(1)},${p.y.toFixed(1)}`; }).join(' ')} {...AXIS} />
      )))}
      {tool && data.nodes.flatMap((n) => drawingPointsOf(view, n.at).map((q, i) => {
        const p = toScreen(q);
        return <circle key={`snap-${n.node}-${i}`} cx={p.x.toFixed(1)} cy={p.y.toFixed(1)} r={4} fill="var(--bg)" stroke="#0b7285" strokeWidth={1.5} />;
      }))}
    </g>
  );
}
