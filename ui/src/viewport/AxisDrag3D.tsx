/**
 * The on-canvas handles of axisDrag.ts over the 3D view: what the operation
 * will make drawn on the model as it goes (a face swept out in green, or in
 * red where it takes away; a plane where it cuts; a box where it moves), the
 * arrow it goes along, and the distance beside it, which can be typed.
 *
 * With one axis (a face's normal) the distance follows the mouse from the
 * moment the face is picked, and a click applies it; with several (a move's
 * x, y, z) an arrow is grabbed and dragged, and letting go applies it. Typing
 * a value (the project's unit, 250, 25cm, 0.25m, -100) holds it; Enter
 * applies, Esc drops it, Tab goes to the next axis; Shift keeps a drag to
 * 10 cm. The right and middle buttons still turn and move the view. An
 * endpoint, a midpoint or a crossing of the model near the cursor gives the
 * distance its foot on the axis lies at (forum topic 362, decision 1080).
 */

import { screenPath } from './screenPath';
import { keyIsForField } from './overlayKeys';
import { useEffect, useRef } from 'react';
import * as THREE from 'three';
import { Check, X } from 'lucide-react';
import { useUi } from '../app/store';
import { useCameraWhile, type Vec3 } from './camera';
import { claimValue } from '../app/valueOwner';
import { add, alongLine, alternateOn, boxEdges3, cancelAxisDrag, commitAxisDrag, distanceTo, endAxisDrag, snapDistance, typedChoice, useAxisDrag } from './axisDrag';
import { snapAt } from './scene3d';
import { activeStorey } from '../engine/session';
import { num } from '../engine/model';
import { formatLength, parseLength } from './liveInput';
import { PrecisionPill } from './PrecisionPill';
import { Docked } from '../shell/OverlayDock';

type Pt = { x: number; y: number };
const ADD = '#2f9e6a', CUT = '#d33f2f', PLANE = '#d99a1e', NEW = '#3a6fd8';

/** What the model's points give a drag: those a distance is taken from. */
const POINT_SNAPS = new Set(['Endpoint', 'Midpoint', 'Intersection']);

export function AxisDrag3D({ camera, canvas, scene }: { camera: React.RefObject<THREE.Camera | null>; canvas: React.RefObject<HTMLElement | null>; scene?: React.RefObject<THREE.Scene | null> }) {
  const { spec, axis, distance, text, option, choice, snap } = useAxisDrag();
  // Drawn again as the camera moves only while it shows something (forum topic 391, decision 4250: idle, each overlay was drawn
  // again on every moving frame, garbage the collector paused panning for).
  useCameraWhile(!!spec);
  const alt = useAxisDrag(alternateOn);
  const input = useRef<HTMLInputElement>(null);
  const grab = useRef(false);
  const swallowUp = useRef(false);
  const tool = useUi((s) => s.tool);
  const startTool = useRef(tool);

  // The tool that began it put away (another tool, Esc in the view): the drag goes too.
  useEffect(() => { if (spec) startTool.current = useUi.getState().tool; }, [spec]);
  useEffect(() => { if (spec && tool !== startTool.current) endAxisDrag(); }, [tool, spec]);
  useEffect(() => () => endAxisDrag(), []);
  useEffect(() => { if (spec) requestAnimationFrame(() => input.current?.focus()); }, [spec, axis]);
  useEffect(() => {
    if (!spec) return;
    return claimValue({ text: () => useAxisDrag.getState().text, set: (text) => useAxisDrag.setState({ text }), enter: () => { if (!typedChoice(useAxisDrag.getState().text)) void commitAxisDrag(typed()); } });
  }, [spec]);

  useEffect(() => {
    if (!spec) return;
    // A drag begins clean: the release of the click that applied the last one may never have come here.
    grab.current = false;
    swallowUp.current = false;
    const inside = (e: PointerEvent) => {
      const r = canvas.current?.getBoundingClientRect();
      return !!r && e.clientX >= r.left && e.clientX <= r.right && e.clientY >= r.top && e.clientY <= r.bottom;
    };
    const rayOf = (e: PointerEvent) => {
      const c = camera.current, r = canvas.current?.getBoundingClientRect();
      if (!c || !r) return null;
      c.updateMatrixWorld();
      const ray = new THREE.Raycaster();
      ray.setFromCamera(new THREE.Vector2(((e.clientX - r.left) / r.width) * 2 - 1, -((e.clientY - r.top) / r.height) * 2 + 1), c);
      return ray.ray;
    };
    const follow = (e: PointerEvent) => {
      const st = useAxisDrag.getState();
      if (!st.spec || (st.text && parseLength(st.text) != null)) return;
      const ray = rayOf(e);
      if (!ray) return;
      const dir = st.spec.axes[st.axis].dir;
      // A point of the model under the cursor: the distance to its foot on the axis.
      const p = scene && !e.shiftKey ? snapAt({ camera, canvas, scene }, e.clientX, e.clientY, { level: num(activeStorey() ?? undefined, 'elevation') }) : null;
      if (p && POINT_SNAPS.has(p.kind)) {
        const d = distanceTo(st.spec.at, dir, p.point);
        useAxisDrag.setState({ distance: st.spec.min != null ? Math.max(st.spec.min, d) : d, snap: { point: p.point, kind: p.kind } });
        return;
      }
      const t = alongLine(st.spec.at, dir, ray.origin, ray.direction);
      if (t != null) useAxisDrag.setState({ distance: snapDistance(t, e.shiftKey, st.spec.min), snap: null });
    };
    const single = spec.axes.length === 1;
    // Ctrl/⌘ held: the spec's alternate while it is down (Push/Pull's new solid, decision 3220).
    const hold = (on: boolean) => { if (useAxisDrag.getState().held !== on) useAxisDrag.setState({ held: on }); };
    const onMove = (e: PointerEvent) => {
      hold(e.ctrlKey || e.metaKey);
      if (single ? e.buttons !== 0 : !grab.current) return;
      follow(e);
      // The view's own hover (the face under the cursor) waits: the face picked stays lit.
      if (inside(e)) e.stopPropagation();
    };
    const onDown = (e: PointerEvent) => {
      if (e.button !== 0 || !inside(e)) return;
      const target = e.target as Element | null;
      if (target?.closest?.('.axis-drag-chip, .axis-drag-value')) return;
      const handle = target?.closest?.('[data-axis]');
      if (single) {
        e.stopPropagation(); e.preventDefault();
        swallowUp.current = true;
        void commitAxisDrag(typed(), e.ctrlKey || e.metaKey);
        return;
      }
      if (handle) {
        e.stopPropagation(); e.preventDefault();
        grab.current = true;
        useAxisDrag.setState({ axis: Number(handle.getAttribute('data-axis')), text: '', distance: 0 });
      }
    };
    const onUp = (e: PointerEvent) => {
      if (swallowUp.current) { swallowUp.current = false; e.stopPropagation(); return; }
      if (!grab.current) return;
      grab.current = false;
      e.stopPropagation();
      void commitAxisDrag(typed(), e.ctrlKey || e.metaKey);
    };
    // Keys typed while the value is not focused (after a click on the chip): a value's characters go to it, Enter applies, Esc drops.
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Control' || e.key === 'Meta') hold(true);
      const el = e.target as HTMLElement | null;
      if (el === input.current || keyIsForField(e, '.axis-drag-chip')) return;
      if (e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); if (!typedChoice(useAxisDrag.getState().text)) void commitAxisDrag(typed(), e.ctrlKey || e.metaKey); }
      else if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); cancelAxisDrag(); }
      // A value's characters go to the value this overlay owns, through keys.ts (decision 378).
    };
    window.addEventListener('pointermove', onMove, true);
    window.addEventListener('pointerdown', onDown, true);
    window.addEventListener('pointerup', onUp, true);
    // A pointer the system cancelled (pen, touch, an OS gesture) drops the drag like Esc.
    const onCancel = () => { swallowUp.current = false; if (!grab.current) return; grab.current = false; cancelAxisDrag(); };
    window.addEventListener('pointercancel', onCancel, true);
    const onKeyUp = (e: KeyboardEvent) => { if (e.key === 'Control' || e.key === 'Meta') hold(false); };
    const onBlur = () => hold(false);
    window.addEventListener('keydown', onKey, true);
    window.addEventListener('keyup', onKeyUp, true);
    window.addEventListener('blur', onBlur);
    return () => {
      window.removeEventListener('keydown', onKey, true);
      window.removeEventListener('keyup', onKeyUp, true);
      window.removeEventListener('blur', onBlur);
      window.removeEventListener('pointermove', onMove, true);
      window.removeEventListener('pointerdown', onDown, true);
      window.removeEventListener('pointerup', onUp, true);
      window.removeEventListener('pointercancel', onCancel, true);
    };
  }, [spec, camera, canvas]);

  if (!spec) return null;
  const rect = canvas.current?.getBoundingClientRect();
  const toScreen = (p: Vec3): Pt | null => {
    const c = camera.current;
    if (!c || !rect) return null;
    c.updateMatrixWorld();
    const v = new THREE.Vector3(p.x, p.y, p.z).project(c);
    if (v.z > 1 || v.z < -1) return null;
    return { x: ((v.x + 1) / 2) * rect.width, y: ((1 - v.y) / 2) * rect.height };
  };
  const typedValue = text ? parseLength(text) : null;
  const d = typedValue ?? distance;
  const along = spec.axes[axis].dir;
  const by = add({ x: 0, y: 0, z: 0 }, along, d);
  const pathOf = (pts: Vec3[], close = true) => screenPath(pts.map(toScreen), close);

  // What it will make, on the model.
  const ghost: React.ReactNode[] = [];
  const pv = spec.preview;
  if (pv.kind === 'prism' && Math.abs(d) > 1e-6) {
    const color = alt || spec.newSolid ? NEW : d > 0 ? ADD : CUT;
    // Several regions (R1): each swept the same.
    [pv.outline, ...(pv.more ?? [])].forEach((ring, r) => {
      const top = ring.map((p) => add(p, by));
      ring.forEach((p, i) => {
        const q = ring[(i + 1) % ring.length];
        const side = pathOf([p, q, add(q, by), add(p, by)]);
        if (side) ghost.push(<path key={`s${r}-${i}`} d={side} fill={color} fillOpacity={0.14} stroke={color} strokeWidth={1} strokeOpacity={0.7} />);
      });
      const cap = pathOf(top);
      if (cap) ghost.push(<path key={`cap${r}`} d={cap} fill={color} fillOpacity={0.32} stroke={color} strokeWidth={2} />);
    });
  }
  if (pv.kind === 'panel' && Math.abs(d) > 1e-6) {
    // A panel previewed as a dashed outline: its two faces and the edges between them.
    const top = pv.outline.map((p) => add(p, by));
    pv.outline.forEach((p, i) => {
      const q = pv.outline[(i + 1) % pv.outline.length];
      const side = pathOf([p, q, add(q, by), add(p, by)]);
      if (side) ghost.push(<path key={`s${i}`} d={side} fill={ADD} fillOpacity={0.08} stroke={ADD} strokeWidth={1.5} strokeDasharray="6 4" />);
    });
    const cap = pathOf(top);
    if (cap) ghost.push(<path key="cap" d={cap} fill="none" stroke={ADD} strokeWidth={2} strokeDasharray="6 4" />);
  }
  if (pv.kind === 'prism' || pv.kind === 'plane' || pv.kind === 'panel') {
    const rings = pv.kind === 'prism' ? [pv.outline, ...(pv.more ?? [])] : [pv.outline];
    rings.forEach((ring, r) => {
      const base = pathOf(ring);
      if (base) ghost.push(<path key={`base${r}`} d={base} fill="none" stroke="var(--accent, #b5532d)" strokeWidth={1.5} strokeDasharray={pv.kind === 'plane' ? '5 4' : undefined} />);
    });
  }
  if (pv.kind === 'plane') {
    const cut = pathOf(pv.outline.map((p) => add(p, by)));
    if (cut) ghost.push(<path key="plane" d={cut} fill={PLANE} fillOpacity={0.3} stroke={PLANE} strokeWidth={2} />);
  }
  if (pv.kind === 'box') {
    boxEdges3(pv.min, pv.max).forEach(([a, b], i) => { const l = pathOf([a, b], false); if (l) ghost.push(<path key={`o${i}`} d={l} stroke="var(--accent, #b5532d)" strokeOpacity={0.45} strokeDasharray="4 4" />); });
    if (Math.abs(d) > 1e-6) boxEdges3(pv.min, pv.max, by).forEach(([a, b], i) => { const l = pathOf([a, b], false); if (l) ghost.push(<path key={`m${i}`} d={l} stroke={ADD} strokeWidth={2} />); });
  }

  // The arrows: from the handles' place carried by the distance, each the way its axis grows.
  const base = add(spec.at, by);
  const from = toScreen(spec.at), at = toScreen(base);
  const arrows = spec.axes.map((ax, i) => {
    const o = at;
    const tip = o && toScreen(add(base, ax.dir, 0.01));
    if (!o || !tip) return null;
    let dx = tip.x - o.x, dy = tip.y - o.y;
    const len = Math.hypot(dx, dy);
    // An axis seen end on has no arrow to drag.
    if (len < 1e-6) return null;
    dx /= len; dy /= len;
    const L = 58;
    const p = (s: number, n: number) => `${(o.x + dx * s - dy * n).toFixed(1)},${(o.y + dy * s + dx * n).toFixed(1)}`;
    const color = ax.color ?? 'var(--accent, #b5532d)';
    const on = axis === i;
    return (
      <g key={i} data-axis={i} className={`axis-handle${on ? ' active' : ''}`} style={{ color }}>
        <line x1={o.x} y1={o.y} x2={o.x + dx * L} y2={o.y + dy * L} className="axis-hit" />
        <line x1={o.x} y1={o.y} x2={o.x + dx * (L - 12)} y2={o.y + dy * (L - 12)} stroke="currentColor" strokeWidth={on ? 3 : 2.2} />
        <polygon points={`${p(L, 0)} ${p(L - 14, 6.5)} ${p(L - 14, -6.5)}`} fill="currentColor" />
        {ax.name && <text x={o.x + dx * (L + 10)} y={o.y + dy * (L + 10)} className="axis-name" fill="currentColor">{ax.name}</text>}
      </g>
    );
  });

  // The point the distance was taken from, and its foot on the axis.
  const snapAt2 = snap && typedValue == null ? toScreen(snap.point) : null;
  const snapFoot = snap && typedValue == null ? toScreen(base) : null;

  // The distance: a dimension line from where it started to where it is, and the value at its end.
  const dim = from && at && Math.hypot(at.x - from.x, at.y - from.y) > 2;
  const shown = `${d > 0 && pv.kind === 'prism' ? '+' : ''}${formatLength(d)}`;
  const labelAt = at ?? from;
  // A keyword typed (J, CUT, INT, NEW, EACH: the choice of what several regions become) sets the choice, not a distance.
  const commitTyped = () => { if (typedChoice(useAxisDrag.getState().text)) return; void commitAxisDrag(typed()); };

  return (
    <>
      <svg className="grip-overlay axis-drag">
        {ghost}
        {dim && <line x1={from!.x} y1={from!.y} x2={at!.x} y2={at!.y} className="axis-dim" />}
        {from && <circle cx={from.x} cy={from.y} r={3.5} className="axis-origin" />}
        {arrows}
        {snapAt2 && snapFoot && <line x1={snapAt2.x} y1={snapAt2.y} x2={snapFoot.x} y2={snapFoot.y} className="sketch-guide magenta" strokeDasharray="3 3" />}
        {snapAt2 && <circle cx={snapAt2.x} cy={snapAt2.y} r={5} className={snap!.kind === 'Midpoint' ? 'sketch-mid' : 'sketch-end'} data-axis-drag="snap" />}
      </svg>
      {snapAt2 && <div className="face-sketch-snap-name" style={{ left: snapAt2.x + 10, top: snapAt2.y + 8 }}>{snap!.kind}</div>}
      {labelAt && (
        <PrecisionPill
          x={labelAt.x + 18}
          y={labelAt.y - 14}
          inputRef={input}
          text={text}
          placeholder={shown}
          bad={Boolean(typedValue == null && text)}
          badge={spec.axes[axis]?.name ?? null}
          badgeColor={spec.axes[axis]?.color ?? null}
          ariaLabel={`${spec.title}: distance`}
          onChange={(v) => useAxisDrag.setState({ text: v })}
          onEnter={commitTyped}
          onKeyDown={(e) => {
            if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); e.nativeEvent.stopImmediatePropagation(); cancelAxisDrag(); }
            else if (e.key === 'Tab' && spec.axes.length > 1) { e.preventDefault(); if (e.repeat) return; useAxisDrag.setState((s) => ({ axis: (s.axis + 1) % spec.axes.length, distance: 0 })); }
          }}
        />
      )}
      <Docked at="bc" order={3}>
        <div className="axis-drag-chip mode-chip">
          <span>{spec.title}</span>
          {spec.hint && <span className="mode-hint">{alt && spec.alternate ? spec.alternate.hint : spec.hint}</span>}
          <span className="mode-hint">{spec.axes.length === 1 ? 'Move the mouse or type a distance · click or Enter applies · Esc cancels' : 'Drag an arrow or type a distance · Tab: next axis · Enter applies · Esc cancels'}</span>
          {spec.options && (
            <span className="axis-drag-options" title={spec.options.label}>
              {spec.options.values.map((v) => (
                <button key={v.value} type="button" className="mode-toggle" aria-pressed={option === v.value} onClick={() => { useAxisDrag.setState({ option: v.value }); input.current?.focus(); }}>{v.label}</button>
              ))}
            </span>
          )}
          {spec.choice && (
            <span className="axis-drag-options" title={spec.choice.label} data-axis-drag="choice">
              {spec.choice.values.map((v) => (
                <button key={v.value} type="button" className="mode-toggle" data-choice={v.value} aria-pressed={choice === v.value} onClick={() => { useAxisDrag.setState({ choice: v.value }); input.current?.focus(); }}>{v.label}</button>
              ))}
            </span>
          )}
          {spec.alternate && (
            <button type="button" className="mode-toggle" data-axis-drag="alternate" aria-pressed={alt} title="Hold Ctrl (⌘ on a Mac) to switch while you click"
              onClick={() => { useAxisDrag.setState((s) => ({ alternate: !s.alternate })); input.current?.focus(); }}>{spec.alternate.label}</button>
          )}
          <button type="button" onClick={commitTyped} title="Apply (Enter)"><Check size={12} />Apply</button>
          <button type="button" className="mode-close" title="Cancel (Esc)" aria-label="Cancel" onClick={cancelAxisDrag}><X size={12} /></button>
        </div>
      </Docked>
    </>
  );

  function typed(): number | null {
    const t = useAxisDrag.getState().text;
    return t ? parseLength(t) : null;
  }
}
