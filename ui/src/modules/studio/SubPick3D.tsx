/**
 * Faces, edges and boundaries picked in the 3D view (docs/plan-direct-3d-modelling.md, stage 2, in-app idea #297, decision
 * 3222): while a mode of the selection filter is on (or Ctrl/⌘ is held, when the user chose Ctrl's hover) and no tool
 * runs, what lies under the cursor is lit (an edge within a few pixels, else the face or the region of it, else a closed
 * region of the outlines drawn on the work plane) and a click picks it instead of the object. The filter's bar and the
 * chip of what is picked (with Push/Pull and DME on a face or a region, Fillet and Chamfer on a Studio solid's edge) stand
 * over the view only while the filter is open, so the view is as it always was until it is.
 */

import { useEffect, useRef, useState } from 'react';
import { X } from 'lucide-react';
import * as THREE from 'three';
import type { Overlay3DProps } from '../../platform/module';
import { useUi } from '../../app/store';
import { activeStorey, query, useSession } from '../../engine/session';
import { formatLength } from '../../engine/unitsStore';
import { useCameraWhile, useCamera } from '../../viewport/camera';
import { useAxisDrag } from '../../viewport/axisDrag';
import { workPlaneView } from '../../viewport/workPlane';
import { useWorkPlane } from '../../viewport/sketch/sketch3d';
import { closeFilter, edgeReach, samePick, setFilter, subLabel, useSubPick, wanted, type SubPick } from '../../viewport/subPick';
import { edgeStep, faceDrag, regionDrag, type RegionDto } from './directTools';

type Pt = { x: number; y: number };

export function SubPick3D({ camera, canvas }: Overlay3DProps) {
  const { filter, hover, picked } = useSubPick();
  const tool = useUi((s) => s.tool);
  const view = useUi((s) => s.view);
  const dragging = useAxisDrag((s) => !!s.spec);
  // Drawn again as the camera moves only while it shows something (forum topic 391, decision 4250: idle, each overlay was drawn
  // again on every moving frame, garbage the collector paused panning for).
  useCameraWhile(view === '3d' && (!!picked || !!hover));
  const [ctrl, setCtrl] = useState(false);
  const ask = useRef(0);
  const want = wanted(filter, ctrl);
  const live = view === '3d' && !tool && !dragging && !!want;

  // Ctrl/⌘ held, for Ctrl's hover.
  useEffect(() => {
    if (!filter.ctrl) return;
    const down = (e: KeyboardEvent) => { if (e.key === 'Control' || e.key === 'Meta') setCtrl(true); };
    const up = (e: KeyboardEvent) => { if (e.key === 'Control' || e.key === 'Meta') setCtrl(false); };
    const blur = () => setCtrl(false);
    window.addEventListener('keydown', down, true);
    window.addEventListener('keyup', up, true);
    window.addEventListener('blur', blur);
    return () => { window.removeEventListener('keydown', down, true); window.removeEventListener('keyup', up, true); window.removeEventListener('blur', blur); };
  }, [filter.ctrl]);

  // Nothing looked for: nothing lit.
  useEffect(() => { if (!live && useSubPick.getState().hover) useSubPick.setState({ hover: null }); }, [live]);
  // Esc lets go of what was picked; the chip goes when the project changes under it.
  useEffect(() => {
    if (!picked) return;
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape' && !useUi.getState().tool && !useAxisDrag.getState().spec) useSubPick.setState({ picked: null }); };
    window.addEventListener('keydown', key);
    return () => window.removeEventListener('keydown', key);
  }, [picked]);

  useEffect(() => {
    if (!live || !want) return;
    const inside = (e: PointerEvent) => {
      const r = canvas.current?.getBoundingClientRect();
      return !!r && e.clientX >= r.left && e.clientX <= r.right && e.clientY >= r.top && e.clientY <= r.bottom && (e.target as Element | null)?.tagName === 'CANVAS';
    };
    /** Pixels a metre is on the screen at a point: how near an edge must be. */
    const pxPerMetre = (p: number[]) => {
      const c = camera.current, r = canvas.current?.getBoundingClientRect();
      if (!c || !r) return 0;
      c.updateMatrixWorld();
      const right = new THREE.Vector3(1, 0, 0).applyQuaternion(c.quaternion);
      const a = new THREE.Vector3(p[0], p[1], p[2]).project(c), b = new THREE.Vector3(p[0] + right.x, p[1] + right.y, p[2] + right.z).project(c);
      return Math.hypot((a.x - b.x) * r.width / 2, (a.y - b.y) * r.height / 2);
    };
    const look = async (x: number, y: number): Promise<SubPick | null> => {
      const probe = useCamera.getState().api?.probe?.(x, y);
      if (!probe) return null;
      const node = probe.hit ? useSession.getState().nodes.get(probe.hit.nodeId) : undefined;
      if (probe.hit?.normal && node && node.type !== 'IfcAnnotation' && (want.faces || want.edges)) {
        const r = await query<{ kind: 'edge' | 'face'; a?: number[]; b?: number[]; normal: number[]; length?: number; outline?: number[][]; side?: string; region?: boolean } | null>('studio.subAt', {
          id: node.id, point: probe.hit.point, normal: probe.hit.normal, edges: want.edges, faces: want.faces, reach: edgeReach(pxPerMetre(probe.hit.point)),
        }).catch(() => null);
        if (r?.kind === 'edge' && r.a && r.b) return { kind: 'edge', id: node.id, name: node.name, point: probe.hit.point, normal: r.normal, a: r.a, b: r.b, length: r.length ?? 0 };
        if (r?.kind === 'face' && r.outline) return { kind: 'face', id: node.id, name: node.name, point: probe.hit.point, normal: r.normal, outline: r.outline, side: r.side ?? 'face', region: r.region };
        return null;
      }
      if (!want.boundaries || (probe.hit && node && node.type !== 'IfcAnnotation')) return null;
      const ui = useUi.getState();
      const work = workPlaneView({ selection: null, planViewId: ui.planViewId, storeyId: ui.storeyId ?? activeStorey()?.id ?? null, sketch: useWorkPlane.getState().plane?.planeId }, useSession.getState().nodes);
      const region = work ? await query<RegionDto | null>('studio.regionAt', { viewId: work.id, ray: probe.ray }).catch(() => null) : null;
      return region ? { kind: 'boundary', ...region } : null;
    };
    let frame = 0;
    const onMove = (e: PointerEvent) => {
      if (e.buttons !== 0 || frame) return;
      if (!inside(e)) { if (useSubPick.getState().hover) useSubPick.setState({ hover: null }); return; }
      const { clientX: x, clientY: y } = e;
      frame = requestAnimationFrame(() => {
        frame = 0;
        const n = ++ask.current;
        void look(x, y).then((p) => { if (n === ask.current && !samePick(p, useSubPick.getState().hover)) useSubPick.setState({ hover: p }); });
      });
    };
    let down: Pt | null = null;
    const onDown = (e: PointerEvent) => { down = e.button === 0 && inside(e) ? { x: e.clientX, y: e.clientY } : null; };
    // A click on what is lit picks it, and the view does not select the object under it.
    const onUp = (e: PointerEvent) => {
      const start = down;
      down = null;
      if (!start || e.button !== 0 || Math.hypot(e.clientX - start.x, e.clientY - start.y) > 4) return;
      const lit = useSubPick.getState().hover;
      if (!lit) { useSubPick.setState({ picked: null }); return; }
      e.stopPropagation();
      useSubPick.setState({ picked: lit });
    };
    window.addEventListener('pointermove', onMove, true);
    window.addEventListener('pointerdown', onDown, true);
    window.addEventListener('pointerup', onUp, true);
    return () => {
      cancelAnimationFrame(frame);
      ask.current++;
      window.removeEventListener('pointermove', onMove, true);
      window.removeEventListener('pointerdown', onDown, true);
      window.removeEventListener('pointerup', onUp, true);
    };
  }, [live, want?.faces, want?.edges, want?.boundaries, camera, canvas]);

  if (view !== '3d') return null;
  const rect = canvas.current?.getBoundingClientRect();
  const toScreen = (p: number[]): Pt | null => {
    const c = camera.current;
    if (!c || !rect) return null;
    c.updateMatrixWorld();
    const v = new THREE.Vector3(p[0], p[1], p[2]).project(c);
    if (v.z > 1 || v.z < -1) return null;
    return { x: ((v.x + 1) / 2) * rect.width, y: ((1 - v.y) / 2) * rect.height };
  };
  const path = (pts: number[][], close: boolean) => {
    const s = pts.map(toScreen);
    if (s.some((q) => !q)) return null;
    return s.map((q, i) => `${i ? 'L' : 'M'}${q!.x.toFixed(1)},${q!.y.toFixed(1)}`).join(' ') + (close ? ' Z' : '');
  };
  const drawn = (p: SubPick, cls: string, key: string) => {
    if (p.kind === 'edge') { const d = path([p.a, p.b], false); return d ? <path key={key} d={d} className={`subpick-edge ${cls}`} /> : null; }
    const d = [p.outline, ...(p.kind === 'boundary' ? p.holes : [])].map((l) => path(l, true)).filter(Boolean).join(' ');
    return d ? <path key={key} d={d} fillRule="evenodd" className={`subpick-face ${cls}`} /> : null;
  };
  const area = (m2: number) => `${(Math.round(m2 * 100) / 100).toLocaleString()} m²`;
  const shapes = [picked && drawn(picked, 'picked', 'p'), hover && !samePick(hover, picked) && drawn(hover, 'hover', 'h')].filter(Boolean);

  return (
    <>
      {shapes.length > 0 && <svg className="grip-overlay subpick-overlay" data-subpick="shapes">{shapes}</svg>}
      {filter.open && (
        <div className="subpick-bar mode-chip" data-subpick="filter">
          <span>Select</span>
          <button type="button" className="mode-toggle" data-mode="faces" aria-pressed={filter.faces} onClick={() => setFilter({ faces: !filter.faces })} title="Pick the face under the cursor instead of the object">Faces</button>
          <button type="button" className="mode-toggle" data-mode="edges" aria-pressed={filter.edges} onClick={() => setFilter({ edges: !filter.edges })} title="Pick the edge under the cursor instead of the object">Edges</button>
          <button type="button" className="mode-toggle" data-mode="boundaries" aria-pressed={filter.boundaries} onClick={() => setFilter({ boundaries: !filter.boundaries })} title="Pick a closed region of the outlines drawn on the level">Boundaries</button>
          <button type="button" className="mode-toggle" data-mode="ctrl" aria-pressed={filter.ctrl} onClick={() => setFilter({ ctrl: !filter.ctrl })} title="Hold Ctrl (⌘ on a Mac) over the model to pick its face or edge, the modes off">Ctrl picks faces and edges</button>
          <button type="button" className="mode-close" title="Close: every mode off" aria-label="Close" data-subpick="close" onClick={closeFilter}><X size={12} /></button>
        </div>
      )}
      {picked && (
        <div className="subpick-chip mode-chip" data-subpick="picked">
          <span>{picked.kind === 'edge' ? 'Edge' : picked.kind === 'face' ? 'Face' : 'Region'}</span>
          <span className="mode-hint">{subLabel(picked, area, formatLength)}</span>
          {picked.kind !== 'edge' && <button type="button" onClick={() => start(picked, 'pushPull')}>Push/Pull</button>}
          {picked.kind !== 'edge' && <button type="button" onClick={() => start(picked, 'dme')}>Extrude new solid (DME)</button>}
          {picked.kind === 'edge' && <button type="button" onClick={() => void edgeStep(picked, 'fillet')}>Fillet edge</button>}
          {picked.kind === 'edge' && <button type="button" onClick={() => void edgeStep(picked, 'chamfer')}>Chamfer edge</button>}
          <button type="button" className="mode-close" title="Let go (Esc)" aria-label="Let go" onClick={() => useSubPick.setState({ picked: null })}><X size={12} /></button>
        </div>
      )}
    </>
  );
}

/** Push/Pull or DME on what was picked: the drag at once, on the face (or its region) or on the closed region. */
function start(p: SubPick, mode: 'pushPull' | 'dme'): void {
  useSubPick.setState({ picked: null, hover: null });
  if (p.kind === 'boundary') { void regionDrag(mode, p); return; }
  if (p.kind === 'face') void faceDrag(mode, { id: p.id, point: p.point, normal: p.normal }, { normal: { x: p.normal[0], y: p.normal[1], z: p.normal[2] }, outline: p.outline.map((q) => ({ x: q[0], y: q[1], z: q[2] })) });
}
