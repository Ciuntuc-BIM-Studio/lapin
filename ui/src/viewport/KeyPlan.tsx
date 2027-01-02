/**
 * The key plan over a view: the active storey's footprint in miniature with
 * north up, and on it what a designer reads at a glance. In 3D: the camera
 * as the viewpoint symbol of a sheet (a dot with its cone of view), the
 * compass stops (seen from N, E, S, W), the four isometrics, the plan from
 * above, perspective or orthographic, "look from section A–A", and a strip
 * with the camera's height against the storeys. Drag the dot to move the
 * camera, drag or click elsewhere to look there, wheel to come closer,
 * double-click to frame everything. In a plan: the part of it on screen. In a
 * section or elevation: where it is cut from and where it looks.
 */

import { useContext, useEffect, useMemo, useRef, useState } from 'react';
import { Docked } from '../shell/OverlayDock';
import { useLeanCallback } from '../app/leanCallback';
import { Compass, X } from 'lucide-react';
import { useInterface } from '../app/interface';
import { useUi } from '../app/store';
import { basePoint, useLocation } from '../app/location';
import { usePaneField } from '../app/pane';
import { activeStorey, execute, query, useSession } from '../engine/session';
import { num, storeys } from '../engine/model';
import type { Vec2 } from '../platform/module';
import { STANDARD, lookOf, useCamera, usePaneCamera, PaneCameraContext, type CameraPose } from './camera';
import { wheelPixels } from './zoom';
import { sectionPoints } from '../modules/core/sections';
import { isPickArea } from './planPick';

const W = 136, H = 104, STRIP = 150;

interface Props {
  mode: '3d' | 'plan' | 'drawing';
  /** A plan: the corners of what is on screen (world), in order round it. */
  frame?: Vec2[] | null;
  onLookAt?: (p: Vec2) => void;
  /** A section or elevation: the view shown. */
  viewId?: string | null;
  /** Folded to its button instead of hidden (View → Interface: Key plan as a button). */
  onFold?: () => void;
}

/** The key plan, or (View → Interface) a button at the view's top right that opens it. */
export function KeyPlan(props: Props) {
  const on = useUi((s) => s.keyPlan);
  const button = useInterface((s) => s.parts.keyPlan === 'button');
  const [open, setOpen] = useState(false);
  if (!on) return null;
  if (button && !open) return (
    <Docked at="tr" order={2}><button type="button" className="icon key-plan-button" data-overlay="key-plan-button" title="Key plan" aria-label="Key plan" onClick={() => setOpen(true)}><Compass size={15} /></button></Docked>
  );
  return <KeyPlanMap {...props} onFold={button ? () => setOpen(false) : undefined} />;
}

/** The storey's footprint: one path of every plan line of its elements, and their bounds. */
function useFootprint(storeyId: string | null) {
  const render = useSession((s) => s.render);
  return useMemo(() => {
    let b: [number, number, number, number] | null = null;
    const polys: number[][] = [];
    for (const r of render.values()) {
      if (r.storeyId !== storeyId) continue;
      for (const it of r.plan) {
        if (it.kind === 'label' || isPickArea(it.kind) || it.kind === 'grid' || it.kind === 'reach' || it.kind.startsWith('room') || it.points.length < 4) continue;
        polys.push(it.points as number[]);
        for (let i = 0; i + 1 < it.points.length; i += 2) {
          const x = it.points[i], y = it.points[i + 1];
          b = b ? [Math.min(b[0], x), Math.min(b[1], y), Math.max(b[2], x), Math.max(b[3], y)] : [x, y, x, y];
        }
      }
    }
    return { polys, bounds: b };
  }, [render, storeyId]);
}

function KeyPlanMap({ mode, frame, onLookAt, viewId, onFold }: Props) {
  const map = useRef<HTMLDivElement>(null);
  // CAD linework with heights (a DXF's 3D lines) in the 3D view: hidden until shown, kept on the view's graphics (Visibility / Graphics, category linework).
  const view3dId = usePaneField('view3dId');
  const nodesForLines = useSession((st) => st.nodes);
  const [linework, setLinework] = useState(false);
  useEffect(() => {
    if (mode !== '3d') return;
    let live = true;
    void query<{ graphics?: { categories?: Record<string, { hidden?: boolean }> } | null }>('view.visibility', { id: view3dId ?? '3d' }).then((v) => { if (live) setLinework(v?.graphics?.categories?.linework?.hidden === false); });
    return () => { live = false; };
  }, [mode, view3dId, nodesForLines]);
  const toggleLinework = () => {
    const next = !linework;
    setLinework(next);
    void execute('view.graphics', { id: view3dId ?? '3d', category: 'linework', value: next ? { hidden: false } : null });
  };
  const on = useUi((s) => s.keyPlan);
  useUi((s) => s.storeyId);
  const nodes = useSession((s) => s.nodes);
  const northAngle = useLocation((s) => basePoint(s.loc).northAngle);
  const storey = activeStorey();
  const { polys, bounds } = useFootprint(storey?.id ?? null);
  // The 3D camera followed only by the 3D view's map (decision 3552): a plan's or a drawing's is not drawn again on each move.
  const ownCamera = useContext(PaneCameraContext);
  const cam = usePaneCamera((st) => (mode === '3d' ? st : null)) ?? (ownCamera ?? useCamera).getState();
  const svg = useRef<SVGSVGElement>(null);
  const drag = useRef<'move' | 'aim' | 'height' | null>(null);

  // The map's scale: the footprint padded, else a default square.
  const b = bounds ?? [-5, -5, 5, 5];
  const cx = (b[0] + b[2]) / 2, cy = (b[1] + b[3]) / 2;
  const k = Math.min(W / Math.max(b[2] - b[0], 2), H / Math.max(b[3] - b[1], 2)) * 0.72;
  const toMap = useLeanCallback((p: { x: number; y: number }) => ({ x: (p.x - cx) * k + W / 2, y: H / 2 - (p.y - cy) * k }), [cx, cy, k]);
  const toWorld = useLeanCallback((x: number, y: number): Vec2 => ({ x: (x - W / 2) / k + cx, y: (H / 2 - y) / k + cy }), [cx, cy, k]);
  const path = useMemo(() => {
    let d = '';
    for (const pts of polys) {
      for (let i = 0; i + 1 < pts.length; i += 2) { const q = toMap({ x: pts[i], y: pts[i + 1] }); d += `${i === 0 ? 'M' : 'L'}${q.x.toFixed(1)} ${q.y.toFixed(1)}`; }
    }
    return d;
  }, [polys, toMap]);

  // The storeys for the height strip, the sections for "look from".
  // Found again when the model changes, not on each camera move (decision 3552).
  const levels = useMemo(() => storeys(useSession.getState()).map((s) => ({ id: s.id, name: s.name, z: num(s, 'elevation') })), [nodes]);
  const zMin = Math.min(0, ...levels.map((l) => l.z)) - 1, zMax = Math.max(6, ...levels.map((l) => l.z)) + 5;
  const zToY = (z: number) => H - ((z - zMin) / (zMax - zMin)) * H;
  const yToZ = (y: number) => zMin + ((H - y) / H) * (zMax - zMin);
  const sections = useMemo(() => [...nodes.values()].filter((n) => n.type === 'LapinView' && n.props.kind === 'section' && sectionPoints(n).length >= 2), [nodes]);
  // The storeys' ticks and the sections' list made once per model, not on each camera move: the 3D map is drawn again on every
  // moving frame, and these were most of what it made (forum topic 391, decision 4250).
  const ticks = useMemo(() => levels.map((l) => <g key={l.id}><line className="tick" x1={STRIP - 4} y1={zToY(l.z)} x2={STRIP + 4} y2={zToY(l.z)} /><title>{l.name}</title></g>),
    // zToY follows the levels (zMin, zMax).
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [levels]);
  const sectionOptions = useMemo(() => sections.map((n) => <option key={n.id} value={n.id}>{n.name}</option>), [sections]);

  if (!on) return null;
  const local = (e: React.PointerEvent | React.MouseEvent | React.WheelEvent) => {
    const r = svg.current!.getBoundingClientRect();
    return { x: ((e.clientX - r.left) / r.width) * 160, y: ((e.clientY - r.top) / r.height) * H };
  };
  const clampBox = (p: { x: number; y: number }) => ({ x: Math.max(5, Math.min(W - 5, p.x)), y: Math.max(5, Math.min(H - 5, p.y)) });

  // ─── 3D: the camera ────────────────────────────────────────────────────
  const api = cam.api;
  const camAt = clampBox(toMap(cam.position));
  const look = lookOf(cam);
  const horizontal = Math.hypot(look.x, look.y);
  const az = horizontal > 1e-6 ? Math.atan2(look.y, look.x) : Math.PI / 2;
  const half = Math.min(0.6, cam.fov * 0.8), len = 24;
  const cone = `M${camAt.x} ${camAt.y}L${camAt.x + Math.cos(az - half) * len} ${camAt.y - Math.sin(az - half) * len}L${camAt.x + Math.cos(az + half) * len} ${camAt.y - Math.sin(az + half) * len}Z`;
  const tgt = clampBox(toMap(cam.target));
  const standard = (p: { azimuth: number; pitch: number }) => api?.orbitTo(p, true);

  const onDown = (e: React.PointerEvent) => {
    if (mode === 'drawing') return;
    (e.target as Element).setPointerCapture?.(e.pointerId);
    const p = local(e);
    if (p.x > W + 4) { if (mode === '3d') { drag.current = 'height'; api?.setHeight(yToZ(p.y)); } return; }
    if (mode === 'plan') { drag.current = 'aim'; onLookAt?.(toWorld(p.x, p.y)); return; }
    if (Math.hypot(p.x - camAt.x, p.y - camAt.y) < 9) { drag.current = 'move'; return; }
    drag.current = 'aim';
    const w = toWorld(p.x, p.y);
    api?.lookAt({ x: w.x, y: w.y, z: cam.target.z });
  };
  const onMove = (e: React.PointerEvent) => {
    const d = drag.current;
    if (!d) return;
    const p = local(e);
    if (d === 'height') { api?.setHeight(yToZ(Math.max(0, Math.min(H, p.y)))); return; }
    const w = toWorld(p.x, p.y);
    if (mode === 'plan') { onLookAt?.(w); return; }
    if (d === 'move') api?.moveTo(w);
    else api?.lookAt({ x: w.x, y: w.y, z: cam.target.z });
  };
  const onUp = () => { drag.current = null; };

  // ─── A section or elevation: its line and its look ─────────────────────
  const view = viewId ? nodes.get(viewId) : undefined;
  let cut: { pts: { x: number; y: number }[]; looks: [{ x: number; y: number }, { x: number; y: number }] } | null = null;
  if (view?.props.kind === 'section' && sectionPoints(view).length >= 2) {
    const pts = sectionPoints(view).map(toMap);
    // The section looks left of its line (on screen y runs down: left of (dx, dy) is (dy, -dx)); a jogged one, left of each end piece.
    const left = (p: { x: number; y: number }, q: { x: number; y: number }) => { const dx = q.x - p.x, dy = q.y - p.y, l = Math.hypot(dx, dy) || 1; return { x: dy / l, y: -dx / l }; };
    cut = { pts, looks: [left(pts[0], pts[1]), left(pts[pts.length - 2], pts[pts.length - 1])] };
  }
  // An elevation in a direction of its own (view.addFreeElevation) looks along `lookAlong`; the arrow points the other way, as the compass ones do.
  const along = view?.props.kind === 'elevation' && view.props.direction === 'custom' && Array.isArray(view.props.lookAlong) ? (view.props.lookAlong as number[]) : null;
  const elevationLook = view?.props.kind === 'elevation' ? (along ? { x: -along[0], y: -along[1] } : ({ south: { x: 0, y: -1 }, north: { x: 0, y: 1 }, east: { x: 1, y: 0 }, west: { x: -1, y: 0 } } as Record<string, { x: number; y: number }>)[String(view.props.direction ?? 'south')]) : null;

  const title = mode === '3d' ? 'Key plan' : mode === 'plan' ? 'On screen' : view?.props.kind === 'elevation' ? 'Seen from' : 'Cut at';
  return (
    <Docked at="tr" order={2} low>
      <div ref={map} className="hud-map" data-overlay="hud-map" data-testid="key-plan">
        <div className="row">
          <span className="eyebrow">{title} · {storey?.name ?? '—'}</span>
          <span className="grow" />
          {onFold
            ? <button type="button" className="icon mini" title="Fold the key plan to its button" aria-label="Fold the key plan to its button" onClick={onFold}><X size={15} /></button>
            : <button type="button" className="icon mini" title="Hide the key plan (View › Key plan brings it back)" aria-label="Hide the key plan (View › Key plan brings it back)" onClick={() => useUi.setState({ keyPlan: false })}><X size={15} /></button>}
        </div>
        <svg ref={svg} viewBox={`0 0 160 ${H}`} data-wheel-zoom onPointerDown={onDown} onPointerMove={onMove} onPointerUp={onUp} onPointerCancel={onUp}
          onWheel={mode === '3d' ? (e) => api?.orbitTo({ distance: Math.max(0.5, cam.distance * Math.exp(wheelPixels(e, H) * 0.002)) }, false) : undefined}
          onDoubleClick={mode === '3d' ? () => api?.fit(true) : undefined}>
          <rect className="map-box" x={0.5} y={0.5} width={W - 1} height={H - 1} />
          {path ? <path className="footprint" d={path} /> : <rect className="footprint empty" x={W / 2 - 20} y={H / 2 - 14} width={40} height={28} />}
          {/* True north: the map is drawn as the project is, so the arrow turns from it by the project's angle. */}
          <g className="north" transform={`translate(10 14) rotate(${-northAngle})`}><path d="M0 6V-6M-3 -2L0 -6L3 -2" /><text x={5} y={-3}>N</text></g>

          {/* What the screen shows: its four corners, so a turned plan (decision 526) shows its turned box on the north-up map. */}
          {mode === 'plan' && frame && frame.length >= 3 && <polygon className="frame" points={frame.map((p) => { const q = toMap(p); return `${q.x},${q.y}`; }).join(' ')} />}

          {cut && (
            <g className="section-mark">
              <polyline fill="none" points={cut.pts.map((p) => `${p.x},${p.y}`).join(' ')} />
              {[cut.pts[0], cut.pts[cut.pts.length - 1]].map((p, i) => <path key={i} d={`M${p.x} ${p.y}l${cut!.looks[i].x * 9} ${cut!.looks[i].y * 9}`} markerEnd="url(#kp-arrow)" />)}
            </g>
          )}
          {elevationLook && (() => {
            const from = { x: W / 2 - elevationLook.x * (W / 2 - 10), y: H / 2 + elevationLook.y * (H / 2 - 10) };
            return <path className="section-mark" d={`M${from.x} ${from.y}l${elevationLook.x * 14} ${-elevationLook.y * 14}`} markerEnd="url(#kp-arrow)" />;
          })()}
          <defs><marker id="kp-arrow" viewBox="0 0 6 6" refX="5" refY="3" markerWidth="5" markerHeight="5" orient="auto"><path d="M0 0L6 3L0 6Z" /></marker></defs>

          {mode === '3d' && (
            <>
              <path className="cone" d={cone} />
              <path className="target" d={`M${tgt.x - 3} ${tgt.y}h6M${tgt.x} ${tgt.y - 3}v6`} />
              <circle className="cam" cx={camAt.x} cy={camAt.y} r={4} />
              {/* The compass stops: seen from the north, the east… and the isometrics in the corners. */}
              <text className="compass" x={W / 2} y={9} textAnchor="middle" onClick={() => standard(STANDARD.N)}>N</text>
              <text className="compass" x={W / 2} y={H - 3} textAnchor="middle" onClick={() => standard(STANDARD.S)}>S</text>
              <text className="compass" x={W - 4} y={H / 2 + 3} textAnchor="end" onClick={() => standard(STANDARD.E)}>E</text>
              <text className="compass" x={4} y={H / 2 + 3} onClick={() => standard(STANDARD.W)}>W</text>
              <path className="iso" d={`M${W - 3} 3l-8 0l8 8z`} onClick={() => standard(STANDARD.NE)}><title>From the north-east</title></path>
              <path className="iso" d={`M${W - 3} ${H - 3}l-8 0l8 -8z`} onClick={() => standard(STANDARD.SE)}><title>From the south-east</title></path>
              <path className="iso" d={`M3 ${H - 3}l8 0l-8 -8z`} onClick={() => standard(STANDARD.SW)}><title>From the south-west</title></path>
              <path className="iso" d="M3 3l8 0l-8 8z" onClick={() => standard(STANDARD.NW)}><title>From the north-west</title></path>
              {/* The height strip: the storeys, and the camera. */}
              <g className="strip">
                <line x1={STRIP} y1={0} x2={STRIP} y2={H} />
                {ticks}
                <path className="cam-h" d={`M${STRIP - 6} ${zToY(cam.position.z)}l-5 -4v8z`}><title>{`Camera at ${cam.position.z.toFixed(1)} m: drag`}</title></path>
              </g>
            </>
          )}
        </svg>
        {mode === '3d' && (
          <div className="hud-map-tools">
            <button type="button" className="cad-toggle" title="The plan from above" onClick={() => standard(STANDARD.plan)}>PLAN</button>
            <button type="button" className={`cad-toggle${cam.ortho ? ' on' : ''}`} title={cam.ortho ? 'Orthographic: click for perspective' : 'Perspective: click for orthographic'} onClick={() => api?.setOrtho(!cam.ortho)}>{cam.ortho ? 'ORTHO' : 'PERSP'}</button>
            {/* Two-point perspective (decision 3132): verticals kept vertical; a perspective's only. */}
            {!cam.ortho && api?.setTwoPoint && <button type="button" className={`cad-toggle${cam.twoPoint ? ' on' : ''}`} data-testid="two-point" aria-pressed={!!cam.twoPoint}
              title="Two-point perspective: the camera looks level with a shifted lens, so vertical edges stay vertical" onClick={() => api.setTwoPoint?.(!cam.twoPoint)}>2P</button>}
            <button type="button" className="cad-toggle" title="Frame everything" onClick={() => api?.fit(true)}>FIT</button>
            <button type="button" className={`cad-toggle${linework ? ' on' : ''}`} title="CAD linework with heights (a DXF's 3D lines) shown in 3D; also under Visibility / Graphics, category linework" aria-pressed={linework} onClick={toggleLinework}>LINES</button>
            {sections.length > 0 && (
              <select className="mini-select" value="" title="Stand at a section's line, looking its way" onChange={(e) => {
                const n = nodes.get(e.target.value);
                if (!n || !api) return;
                const [s0, e0] = sectionPoints(n);
                const s = [s0.x, s0.y], en = [e0.x, e0.y];
                const dx = en[0] - s[0], dy = en[1] - s[1], l = Math.hypot(dx, dy) || 1;
                const lookDir = { x: -dy / l, y: dx / l };
                const mid = { x: (s[0] + en[0]) / 2, y: (s[1] + en[1]) / 2 };
                const z = (levels[0]?.z ?? 0) + 1.6;
                const pose: CameraPose = { azimuth: Math.atan2(lookDir.y, lookDir.x), pitch: 0, distance: Math.max(l, 8), target: { x: mid.x + lookDir.x * Math.max(l, 8) * 0.5, y: mid.y + lookDir.y * Math.max(l, 8) * 0.5, z } };
                api.orbitTo(pose, true);
              }}>
                <option value="">Look from…</option>
                {sectionOptions}
              </select>
            )}
          </div>
        )}
      </div>
    </Docked>
  );
}
