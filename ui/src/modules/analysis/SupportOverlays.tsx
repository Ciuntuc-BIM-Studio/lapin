/** The support symbols on the views: placed supports solid, derived supports hollow with their source; clicking one selects it (a derived one selects its physical support). The Support tool shows every analysis node as a snap marker. */

import * as THREE from 'three';
import { useUi, select } from '../../app/store';
import { useSession } from '../../engine/session';
import type { DrawingOverlayProps, PlanOverlayProps } from '../../platform/module';
import { useCamera } from '../../viewport/camera';
import { drawingPointOf, useSupportView, useSupportsData, visibleOnStorey } from './nodeSupports';
import { SupportGlyph } from './SupportGlyphs';

const pick = (id: string | null | undefined) => { if (id && useSession.getState().nodes.has(id)) select(id); };

export function Supports3D({ camera, canvas }: { camera: React.RefObject<THREE.Camera | null>; canvas: React.RefObject<HTMLElement | null> }) {
  useCamera();
  const show = useSupportView((s) => s.show);
  const tool = useUi((s) => s.tool === 'analysis.support');
  const data = useSupportsData(show || tool);
  const cam = camera.current, rect = canvas.current?.getBoundingClientRect();
  if (!data || (!show && !tool) || !cam || !rect) return null;
  cam.updateMatrixWorld();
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
      {tool && data.nodes.map((n) => {
        const p = project(n.at);
        return p ? <circle key={`snap-${n.node}`} cx={p.x.toFixed(1)} cy={p.y.toFixed(1)} r={4} fill="var(--bg)" stroke="#0b7285" strokeWidth={1.5} pointerEvents={show ? 'all' : undefined} /> : null;
      })}
    </svg>
  );
}

export function SupportNodesPlan({ toScreen, view }: PlanOverlayProps) {
  const show = useSupportView((s) => s.show);
  const tool = useUi((s) => s.tool === 'analysis.support');
  const data = useSupportsData(show || tool);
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
      {tool && data.nodes.filter((n) => here(n.storeyId)).map((n) => {
        const p = toScreen({ x: n.at[0]!, y: n.at[1]! });
        return <circle key={`snap-${n.node}`} cx={p.x.toFixed(1)} cy={p.y.toFixed(1)} r={4} fill="var(--bg)" stroke="#0b7285" strokeWidth={1.5} />;
      })}
    </g>
  );
}

export function SupportNodesDrawing({ toScreen, drawing }: DrawingOverlayProps) {
  const show = useSupportView((s) => s.show);
  const tool = useUi((s) => s.tool === 'analysis.support');
  const data = useSupportsData(show || tool);
  const view = drawing;
  if (!data || (!show && !tool) || !view || (!view.frame && !view.frames?.length)) return null;
  const pointOf = (at: number[]) => drawingPointOf(view, at);
  const placedNodes = show ? data.supports.map((s) => pointOf(s.nodeAt ?? s.at)).filter((p) => p != null) : [];
  const derivedNodes = show ? data.derived.map((d) => pointOf(d.at)).filter((p) => p != null) : [];
  return (
    <g className="analysis-support-drawing" data-testid="supports-drawing" data-supports={placedNodes.length + derivedNodes.length}>
      {show && data.derived.map((d) => {
        const q = pointOf(d.at);
        if (!q) return null;
        const p = toScreen(q);
        return <SupportGlyph key={d.node} kind={d.kind} x={p.x} y={p.y} placed={false} label={d.name} onSelect={d.hostId ? () => pick(d.hostId) : undefined} />;
      })}
      {show && data.supports.map((s) => {
        const q = pointOf(s.nodeAt ?? s.at);
        if (!q) return null;
        const p = toScreen(q);
        return <SupportGlyph key={s.id} kind={s.kind} x={p.x} y={p.y} placed label={s.detached || s.conflict ? `${s.name} !` : s.name} onSelect={() => pick(s.id)} />;
      })}
      {tool && data.nodes.map((n) => {
        const q = pointOf(n.at);
        if (!q) return null;
        const p = toScreen(q);
        return <circle key={`snap-${n.node}`} cx={p.x.toFixed(1)} cy={p.y.toFixed(1)} r={4} fill="var(--bg)" stroke="#0b7285" strokeWidth={1.5} />;
      })}
    </g>
  );
}
