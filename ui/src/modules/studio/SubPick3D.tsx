/**
 * Faces, edges and boundaries picked in the 3D view (docs/plan-direct-3d-modelling.md, stage 2, in-app idea #297, decision
 * 3222): while a mode of the selection filter is on (or Ctrl/⌘ is held, when the user chose Ctrl's hover) and no tool
 * runs, what lies under the cursor is lit (an edge within a few pixels, else the face or the region of it, else a closed
 * region of the outlines drawn on the work plane) and a click picks it instead of the object. The filter's bar and the
 * chip of what is picked (with Push/Pull and DME on a face or a region, Fillet and Chamfer on a Studio solid's edge, Move on an
 * edge, a corner or a line across a face: docs/plan-studio-move-edges.md S3) stand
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
import { allPicked, closeFilter, edgeReach, movable, pickOf, samePick, setFilter, subLabel, useSubPick, vertexReach, wanted, withPick, type SubAtAnswer, type SubPick } from '../../viewport/subPick';
import { beginSubMove, refusedOf, useSubMove } from './subMoveStore';
import { t } from '../../i18n';
import { edgeStep, faceDrag, regionDrag, regionsDrag, type RegionDto } from './directTools';
import { rayOnPlane, type RegionPick } from './regionPicks';
import { Docked } from '../../shell/OverlayDock';

type Pt = { x: number; y: number };
/** Whether the pointer is on a gizmo's handle (the sub-pick's arrows, the selection's gizmo): a press there is the gizmo's, never a pick. */
const onGizmo = (e: Event): boolean => !!(e.target as Element | null)?.closest?.('[data-subgizmo], [data-gizmo], .gizmo3d-space');

export function SubPick3D({ camera, canvas }: Overlay3DProps) {
  const { filter, hover, picked, also } = useSubPick();
  const picks = allPicked({ picked, also });
  const tool = useUi((s) => s.tool);
  const view = useUi((s) => s.view);
  const dragging = useAxisDrag((s) => !!s.spec);
  const moving = useSubMove((s) => !!s.job);
  // Drawn again as the camera moves only while it shows something (forum topic 391, decision 4250: idle, each overlay was drawn
  // again on every moving frame, garbage the collector paused panning for).
  useCameraWhile(view === '3d' && (!!picked || !!hover));
  const [ctrl, setCtrl] = useState(false);
  const ask = useRef(0);
  const want = wanted(filter, ctrl);
  const live = view === '3d' && !tool && !dragging && !moving && !!want;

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
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape' && !useUi.getState().tool && !useAxisDrag.getState().spec) useSubPick.setState({ picked: null, also: [] }); };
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
      let probe = useCamera.getState().api?.probe?.(x, y);
      if (!probe) return null;
      let node = probe.hit ? useSession.getState().nodes.get(probe.hit.nodeId) : undefined;
      // A line drawn on a solid's face lies over it: the face under it is looked at (the line is picked from the face, studio.subAt).
      if (node?.type === 'IfcAnnotation' && (want.faces || want.edges || want.vertices)) {
        const under = useCamera.getState().api?.probe?.(x, y, { skipAnnotations: true });
        const solid = under?.hit ? useSession.getState().nodes.get(under.hit.nodeId) : undefined;
        if (under && solid && solid.type !== 'IfcAnnotation') { probe = under; node = solid; }
      }
      if (probe.hit?.normal && node && node.type !== 'IfcAnnotation' && (want.faces || want.edges || want.vertices)) {
        // Corners first (a few pixels further than edges), then edges and lines across the face, then the face (studio.subAt's order).
        const px = pxPerMetre(probe.hit.point);
        const r = await query<SubAtAnswer | null>('studio.subAt', {
          id: node.id, point: probe.hit.point, normal: probe.hit.normal, edges: want.edges, faces: want.faces, vertices: want.vertices, reach: edgeReach(px), vertexReach: vertexReach(px),
        }).catch(() => null);
        return pickOf(r, node, { point: probe.hit.point, normal: probe.hit.normal });
      }
      if (!want.boundaries || (probe.hit && node && node.type !== 'IfcAnnotation')) return null;
      const ui = useUi.getState();
      const work = workPlaneView({ selection: null, planViewId: ui.planViewId, storeyId: ui.storeyId ?? activeStorey()?.id ?? null, sketch: useWorkPlane.getState().plane?.planeId }, useSession.getState().nodes);
      const region = work ? await query<RegionDto | null>('studio.regionAt', { viewId: work.id, ray: probe.ray }).catch(() => null) : null;
      return region ? { kind: 'boundary', ...region, point: rayOnPlane(probe.ray, region.normal, region.outline[0]!) ?? undefined } : null;
    };
    let frame = 0;
    const onMove = (e: PointerEvent) => {
      if (e.buttons !== 0 || frame) return;
      // Over a gizmo's handle, the handle wins: nothing of the solid under it lights (the owner's film, 01.01.2027).
      if (onGizmo(e)) { ask.current++; if (useSubPick.getState().hover) useSubPick.setState({ hover: null }); return; }
      if (!inside(e)) { if (useSubPick.getState().hover) useSubPick.setState({ hover: null }); return; }
      const { clientX: x, clientY: y } = e;
      frame = requestAnimationFrame(() => {
        frame = 0;
        const n = ++ask.current;
        void look(x, y).then((p) => { if (n === ask.current && !samePick(p, useSubPick.getState().hover)) useSubPick.setState({ hover: p }); });
      });
    };
    let down: Pt | null = null;
    const onDown = (e: PointerEvent) => { down = e.button === 0 && inside(e) && !onGizmo(e) ? { x: e.clientX, y: e.clientY } : null; };
    // A click on what is lit picks it, and the view does not select the object under it.
    const onUp = (e: PointerEvent) => {
      const start = down;
      down = null;
      if (!start || e.button !== 0 || Math.hypot(e.clientX - start.x, e.clientY - start.y) > 4) return;
      const lit = useSubPick.getState().hover;
      if (!lit) { if (!e.shiftKey) useSubPick.setState({ picked: null, also: [] }); return; }
      e.stopPropagation();
      // Shift-click adds an edge, a corner or a line of the same solid to the picks, or takes it off (S4: they move together).
      if (e.shiftKey) { useSubPick.setState(withPick(useSubPick.getState(), lit)); return; }
      // MOVEEDGE / MOVEVERTEX waiting: the move begins on what is picked.
      if (useSubPick.getState().moveNext && movable(lit)) { useSubPick.setState({ picked: lit, also: [], moveNext: false }); void beginSubMove(lit); return; }
      useSubPick.setState({ picked: lit, also: [] });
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
  }, [live, want?.faces, want?.edges, want?.vertices, want?.boundaries, camera, canvas]);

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
    if (p.kind === 'edge' || p.kind === 'line') {
      // A curved edge lit whole (S4), a closed loop closed.
      const d = path(p.kind === 'line' ? p.points : p.chain ?? [p.a, p.b], p.kind === 'line' ? !!p.closed : !!p.closed);
      return d ? <path key={key} d={d} className={`subpick-edge ${cls}`} data-subpick-kind={p.kind} data-subpick-curve={p.kind === 'edge' && p.chain ? 'whole' : undefined} /> : null;
    }
    if (p.kind === 'vertex') { const q = toScreen(p.point); return q ? <circle key={key} cx={q.x} cy={q.y} r={cls === 'picked' ? 6 : 5} className={`subpick-vertex ${cls}`} data-subpick-kind="vertex" /> : null; }
    const d = [p.outline, ...(p.kind === 'boundary' ? p.holes : [])].map((l) => path(l, true)).filter(Boolean).join(' ');
    return d ? <path key={key} d={d} fillRule="evenodd" className={`subpick-face ${cls}`} /> : null;
  };
  const area = (m2: number) => `${(Math.round(m2 * 100) / 100).toLocaleString()} m²`;
  const shapes = [...picks.map((p, i) => drawn(p, 'picked', `p${i}`)), hover && !picks.some((p) => samePick(hover, p)) && drawn(hover, 'hover', 'h')].filter(Boolean);
  const several = picks.length > 1;
  const why = picks.every(movable) ? picks.map((p) => refusedOf(p as Parameters<typeof refusedOf>[0])).find(Boolean) ?? null : null;

  return (
    <>
      {shapes.length > 0 && <svg className="grip-overlay subpick-overlay" data-subpick="shapes">{shapes}</svg>}
      {filter.open && (
        <Docked at="bl" order={6}>
          <div className="subpick-bar mode-chip" data-subpick="filter">
            <span>Select</span>
            <button type="button" className="mode-toggle" data-mode="faces" aria-pressed={filter.faces} onClick={() => setFilter({ faces: !filter.faces })} title="Pick the face under the cursor instead of the object">Faces</button>
            <button type="button" className="mode-toggle" data-mode="edges" aria-pressed={filter.edges} onClick={() => setFilter({ edges: !filter.edges })} title="Pick the edge under the cursor instead of the object">Edges</button>
            <button type="button" className="mode-toggle" data-mode="vertices" aria-pressed={filter.vertices} onClick={() => setFilter({ vertices: !filter.vertices })} title="Pick a corner of a Studio solid under the cursor, to move it">Vertices</button>
            <button type="button" className="mode-toggle" data-mode="boundaries" aria-pressed={filter.boundaries} onClick={() => setFilter({ boundaries: !filter.boundaries })} title="Pick a closed region of the outlines drawn on the level">Boundaries</button>
            <button type="button" className="mode-toggle" data-mode="ctrl" aria-pressed={filter.ctrl} onClick={() => setFilter({ ctrl: !filter.ctrl })} title="Hold Ctrl (⌘ on a Mac) over the model to pick its face or edge, the modes off">Ctrl</button>
            <button type="button" className="mode-close" title="Close: every mode off" aria-label="Close" data-subpick="close" onClick={closeFilter}><X size={12} /></button>
          </div>
        </Docked>
      )}
      {picked && (
        <Docked at="bc" order={4}>
          <div className="subpick-chip mode-chip" data-subpick="picked" data-subpick-count={picks.length}>
            {several ? <span>Picked</span> : <span>{picked.kind === 'edge' && picked.chain ? 'Curved edge' : picked.kind === 'line' && picked.closed ? 'Loop on the face' : picked.kind === 'vertex' && picked.draftId ? 'Point of the lines drawn' : CHIP[picked.kind]}</span>}
            <span className="mode-hint" data-no-i18n={several || undefined}>{several ? `${'name' in picked ? picked.name : ''} · ${t('{n} picks').replace('{n}', String(picks.length))}` : subLabel(picked, area, formatLength)}</span>
            {movable(picked) && (
              <button type="button" data-subpick="move" className={why ? 'refused' : undefined}
                title={why ?? 'Move it, the faces round it following (M)'}
                onClick={() => void beginSubMove(picks)}>Move</button>
            )}
            {movable(picked) && <span className="mode-hint" data-subpick="shift">Shift-click adds more</span>}
            {(picked.kind === 'face' || picked.kind === 'boundary') && <button type="button" onClick={() => start(picks, 'pushPull')}>Push/Pull</button>}
            {(picked.kind === 'face' || picked.kind === 'boundary') && <button type="button" onClick={() => start(picks, 'dme')}>Extrude new solid (DME)</button>}
            {(picked.kind === 'face' || picked.kind === 'boundary') && !several && <span className="mode-hint" data-subpick="shift-regions">Shift-click adds more</span>}
            {picked.kind === 'edge' && !several && <button type="button" onClick={() => void edgeStep(picked, 'fillet')}>Fillet edge</button>}
            {picked.kind === 'edge' && !several && <button type="button" onClick={() => void edgeStep(picked, 'chamfer')}>Chamfer edge</button>}
            <button type="button" className="mode-close" title="Let go (Esc)" aria-label="Let go" onClick={() => useSubPick.setState({ picked: null, also: [] })}><X size={12} /></button>
          </div>
        </Docked>
      )}
    </>
  );
}

/** What the chip calls what is picked. */
const CHIP: Record<SubPick['kind'], string> = { face: 'Face', edge: 'Edge', vertex: 'Vertex', line: 'Line across the face', boundary: 'Region' };

/** A face or a region picked, as several regions are extruded (R1): by its view or its element, and a point inside it. */
function asRegion(p: SubPick): RegionPick | null {
  if (p.kind === 'boundary') return { viewId: p.viewId, point: p.point ?? p.outline[0]!, normal: p.normal, outline: p.outline, holes: p.holes, area: p.area, storeyId: p.storeyId };
  if (p.kind === 'face') return { id: p.id, name: p.name, point: p.point, normal: p.normal, outline: p.outline, holes: [], area: 0 };
  return null;
}

/** Push/Pull or DME on what was picked: the drag at once, on the face (or its region) or on the closed region; several, on them all. */
function start(all: SubPick[], mode: 'pushPull' | 'dme'): void {
  const p = all[0]!;
  useSubPick.setState({ picked: null, also: [], hover: null });
  if (all.length > 1) { void regionsDrag(mode, all.map(asRegion).filter((r): r is RegionPick => !!r)); return; }
  if (p.kind === 'boundary') { void regionDrag(mode, p); return; }
  if (p.kind === 'face') void faceDrag(mode, { id: p.id, point: p.point, normal: p.normal }, { normal: { x: p.normal[0], y: p.normal[1], z: p.normal[2] }, outline: p.outline.map((q) => ({ x: q[0], y: q[1], z: q[2] })) });
}
