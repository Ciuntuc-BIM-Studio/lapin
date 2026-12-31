/**
 * Several regions picked in the 3D view (docs/plan-sketch-regions-parts.md §1, stage R1): while Push/Pull or DME waits for its
 * pick, Shift+click or Ctrl+click (⌘ on a Mac) adds a region (or a face) and takes it off when it is picked, Ctrl+Shift+click only
 * takes off, a box with Shift adds the regions wholly inside it and with Ctrl+Shift takes them off; Backspace takes off the last,
 * Esc clears them (a second Esc ends the command), Enter or a right click goes on to the distance. The picks are filled, the region
 * under the cursor lighter, with a + or − beside the cursor; the chip counts them and their area. A plain click is the tool's, as
 * before. EXTRUDE's Regions (the command line) shows its picks here too.
 */

import { useEffect, useRef, useState } from 'react';
import { Check, X } from 'lucide-react';
import * as THREE from 'three';
import type { Overlay3DProps } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { activeStorey, query, useSession } from '../../engine/session';
import { useCamera, useCameraWhile } from '../../viewport/camera';
import { useAxisDrag } from '../../viewport/axisDrag';
import { workPlaneView } from '../../viewport/workPlane';
import { useWorkPlane } from '../../viewport/sketch/sketch3d';
import { Docked } from '../../shell/OverlayDock';
import { t } from '../../i18n';
import { faceOrRegion, regionsDrag } from './directTools';
import {
  applyRegionBox, applyRegionClick, clearRegionPicks, cursorSign, dropLastRegion, picksArea, sameRegion, setRegionPicks, useRegionPicks,
  type PickMods, type RegionPick,
} from './regionPicks';

type Pt = { x: number; y: number };
const TOOLS: Record<string, 'pushPull' | 'dme'> = { 'studio.pushPull': 'pushPull', 'studio.dme': 'dme' };

export function RegionPicks3D({ camera, canvas }: Overlay3DProps) {
  const { picks, tool: pickedFor } = useRegionPicks();
  const toolId = useUi((s) => s.tool);
  const view = useUi((s) => s.view);
  const dragging = useAxisDrag((s) => !!s.spec);
  const tool = toolId ? TOOLS[toolId] ?? null : null;
  const live = view === '3d' && !!tool && !dragging;
  const [mods, setMods] = useState<PickMods>({ shift: false, ctrl: false });
  const [hover, setHover] = useState<{ pick: RegionPick; at: Pt } | null>(null);
  const [box, setBox] = useState<{ a: Pt; b: Pt } | null>(null);
  const ask = useRef(0);
  useCameraWhile(view === '3d' && (picks.length > 0 || !!hover));

  // The tool put away (another tool, the command ended): its picks go too. EXTRUDE's are the command line's.
  useEffect(() => { if (pickedFor && pickedFor !== 'extrude' && pickedFor !== tool) clearRegionPicks(); }, [tool, pickedFor]);
  useEffect(() => { if (!live) { setHover(null); setBox(null); } }, [live]);

  useEffect(() => {
    if (!live || !tool) return;
    const rect = () => canvas.current?.getBoundingClientRect();
    const inside = (e: { clientX: number; clientY: number; target: EventTarget | null }) => {
      const r = rect();
      return !!r && e.clientX >= r.left && e.clientX <= r.right && e.clientY >= r.top && e.clientY <= r.bottom && (e.target as Element | null)?.tagName === 'CANVAS';
    };
    /** The region (or flat face) under a point of the screen, as Push/Pull would take it; null when none. */
    const look = async (x: number, y: number): Promise<RegionPick | null> => {
      const probe = useCamera.getState().api?.probe?.(x, y);
      if (!probe) return null;
      const node = probe.hit ? useSession.getState().nodes.get(probe.hit.nodeId) : undefined;
      const r = await faceOrRegion({ points: [], entity: node, face: probe.hit?.normal ? { point: probe.hit.point, normal: probe.hit.normal } : undefined, ray: probe.ray }, true);
      return r ? (r.kind === 'face' ? r.region : r.pick) : null;
    };
    const keys = (e: { shiftKey: boolean; ctrlKey: boolean; metaKey: boolean }): PickMods => ({ shift: e.shiftKey, ctrl: e.ctrlKey || e.metaKey });
    let down: { x: number; y: number; mods: PickMods; box: boolean } | null = null;
    let frame = 0;
    const onMove = (e: PointerEvent) => {
      const m = keys(e);
      setMods((was) => (was.shift === m.shift && was.ctrl === m.ctrl ? was : m));
      if (down && (e.buttons & 1)) {
        if (Math.hypot(e.clientX - down.x, e.clientY - down.y) > 4) { down.box = true; setBox({ a: { x: down.x, y: down.y }, b: { x: e.clientX, y: e.clientY } }); }
        return;
      }
      if (frame) return;
      const wants = m.shift || m.ctrl || useRegionPicks.getState().picks.length > 0;
      if (!wants || !inside(e)) { setHover(null); return; }
      const { clientX: x, clientY: y } = e;
      frame = requestAnimationFrame(() => {
        frame = 0;
        const n = ++ask.current;
        const r = rect();
        void look(x, y).then((p) => { if (n === ask.current) setHover(p && r ? { pick: p, at: { x: x - r.left, y: y - r.top } } : null); });
      });
    };
    // Shift or Ctrl held: the press is this overlay's (a click picks or takes off, a drag is a box), not the view's nor the tool's.
    const onDown = (e: PointerEvent) => {
      if (e.button !== 0 || !inside(e) || !(e.shiftKey || e.ctrlKey || e.metaKey)) { down = null; return; }
      e.stopPropagation(); e.preventDefault();
      down = { x: e.clientX, y: e.clientY, mods: keys(e), box: false };
    };
    const onUp = (e: PointerEvent) => {
      const d = down;
      down = null;
      if (!d || e.button !== 0) return;
      e.stopPropagation(); e.preventDefault();
      setBox(null);
      if (d.box) { void boxPick(d, { x: e.clientX, y: e.clientY }); return; }
      void look(e.clientX, e.clientY).then((lit) => {
        if (!lit) return;
        const s = useRegionPicks.getState();
        const r = applyRegionClick(s.picks, lit, d.mods);
        if (r.refused) notify(r.refused);
        setRegionPicks(r.picks, tool);
      });
    };
    /** A box's regions: on the picks' plane (their view, or their face), else on the work plane; wholly inside it. */
    const boxPick = async (d: { x: number; y: number; mods: PickMods }, b: Pt) => {
      const api = useCamera.getState().api;
      const corners = [[d.x, d.y], [b.x, d.y], [b.x, b.y], [d.x, b.y]].map(([x, y]) => api?.probe?.(x!, y!)?.ray).filter(Boolean);
      if (corners.length < 4) return;
      const first = useRegionPicks.getState().picks[0];
      const ui = useUi.getState();
      const work = first ? null : workPlaneView({ selection: null, planViewId: ui.planViewId, storeyId: ui.storeyId ?? activeStorey()?.id ?? null, sketch: useWorkPlane.getState().plane?.planeId }, useSession.getState().nodes);
      const on = first ? (first.id ? { id: first.id, point: first.point, normal: first.normal } : { viewId: first.viewId }) : work ? { viewId: work.id } : null;
      if (!on) return;
      const found = await query<{ outline: number[][]; holes: number[][][]; point: number[]; normal: number[]; area: number }[] | null>('studio.regionsIn', { ...on, corners }).catch(() => null);
      if (!found) return;
      const picksIn: RegionPick[] = found.map((f) => ({ ...(first?.id ? { id: first.id, name: first.name } : { viewId: (on as { viewId: string }).viewId }), point: f.point, normal: first?.id ? first.normal : f.normal, outline: f.outline, holes: f.holes, area: f.area }));
      setRegionPicks(applyRegionBox(useRegionPicks.getState().picks, picksIn, d.mods), tool);
    };
    // Enter (or a right click) goes on with the picks, Backspace takes off the last, Esc clears them (a second Esc ends the tool).
    const onKey = (e: KeyboardEvent) => {
      const m = keys(e);
      setMods((was) => (was.shift === m.shift && was.ctrl === m.ctrl ? was : m));
      if (e.type !== 'keydown') return;
      const { picks: now } = useRegionPicks.getState();
      if (!now.length) return;
      const el = e.target as HTMLElement | null;
      if (el && (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA' || el.isContentEditable)) return;
      if (e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); void regionsDrag(tool, now); }
      else if (e.key === 'Backspace') { e.preventDefault(); e.stopPropagation(); dropLastRegion(); }
      else if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); clearRegionPicks(); }
    };
    const onMenu = (e: MouseEvent) => {
      if (!useRegionPicks.getState().picks.length || !inside(e)) return;
      e.preventDefault(); e.stopPropagation();
      // Ctrl+click on a Mac comes as a right click too: it picked, it does not go on.
      if (e.ctrlKey) return;
      void regionsDrag(tool, useRegionPicks.getState().picks);
    };
    window.addEventListener('pointermove', onMove, true);
    window.addEventListener('pointerdown', onDown, true);
    window.addEventListener('pointerup', onUp, true);
    window.addEventListener('keydown', onKey, true);
    window.addEventListener('keyup', onKey, true);
    window.addEventListener('contextmenu', onMenu, true);
    return () => {
      cancelAnimationFrame(frame);
      ask.current++;
      window.removeEventListener('pointermove', onMove, true);
      window.removeEventListener('pointerdown', onDown, true);
      window.removeEventListener('pointerup', onUp, true);
      window.removeEventListener('keydown', onKey, true);
      window.removeEventListener('keyup', onKey, true);
      window.removeEventListener('contextmenu', onMenu, true);
    };
  }, [live, tool, camera, canvas]);

  if (view !== '3d' || (!picks.length && !hover && !box)) return null;
  const r = canvas.current?.getBoundingClientRect();
  const toScreen = (p: number[]): Pt | null => {
    const c = camera.current;
    if (!c || !r) return null;
    c.updateMatrixWorld();
    const v = new THREE.Vector3(p[0], p[1], p[2]).project(c);
    if (v.z > 1 || v.z < -1) return null;
    return { x: ((v.x + 1) / 2) * r.width, y: ((1 - v.y) / 2) * r.height };
  };
  const path = (p: RegionPick) => {
    const loops = [p.outline, ...p.holes].map((l) => {
      const s = l.map(toScreen);
      return s.some((q) => !q) ? null : s.map((q, i) => `${i ? 'L' : 'M'}${q!.x.toFixed(1)},${q!.y.toFixed(1)}`).join(' ') + ' Z';
    });
    return loops.some((l) => !l) ? null : loops.join(' ');
  };
  const sign = hover ? cursorSign(picks, hover.pick, mods) : null;
  const hoverPicked = hover && picks.some((p) => sameRegion(p, hover.pick));
  const area = (Math.round(picksArea(picks) * 100) / 100).toFixed(2);
  return (
    <>
      <svg className="grip-overlay subpick-overlay" data-region-picks={picks.length}>
        {picks.map((p, i) => { const d = path(p); return d ? <path key={i} d={d} fillRule="evenodd" className="subpick-face picked" data-region-pick="picked" /> : null; })}
        {hover && !hoverPicked && (() => { const d = path(hover.pick); return d ? <path d={d} fillRule="evenodd" className="subpick-face hover" data-region-pick="hover" /> : null; })()}
        {box && r && <rect x={Math.min(box.a.x, box.b.x) - r.left} y={Math.min(box.a.y, box.b.y) - r.top} width={Math.abs(box.b.x - box.a.x)} height={Math.abs(box.b.y - box.a.y)} className={`region-box ${mods.shift && mods.ctrl ? 'off' : 'add'}`} fill="none" stroke="currentColor" strokeDasharray={mods.shift && mods.ctrl ? '6 4' : undefined} />}
      </svg>
      {hover && sign && <div className="region-pick-sign" data-region-sign={sign === '+' ? 'add' : 'off'} style={{ position: 'absolute', left: hover.at.x + 14, top: hover.at.y + 10, pointerEvents: 'none', fontWeight: 700 }}>{sign}</div>}
      {picks.length > 0 && (
        <Docked at="bc" order={4}>
          <div className="subpick-chip mode-chip" data-region-picks-chip={picks.length}>
            <span data-no-i18n>{t(picks.length === 1 ? '{n} region, {a} m²' : '{n} regions, {a} m²').replace('{n}', String(picks.length)).replace('{a}', area)}</span>
            <span className="mode-hint">Shift or Ctrl+click adds or takes off · Ctrl+Shift takes off · Backspace: the last off</span>
            {pickedFor !== 'extrude' && tool && <button type="button" data-region-picks="go" title="Go on to the distance (Enter, or a right click)" onClick={() => void regionsDrag(tool, picks)}><Check size={12} />Extrude</button>}
            <button type="button" data-region-picks="clear" title="Let go of the regions picked (Esc)" onClick={clearRegionPicks}>Clear</button>
            <button type="button" className="mode-close" title="Let go (Esc)" aria-label="Let go" onClick={clearRegionPicks}><X size={12} /></button>
          </div>
        </Docked>
      )}
    </>
  );
}
