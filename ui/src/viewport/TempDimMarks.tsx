/**
 * Temporary dimensions as drawn over a view (decision 511): each a line with its witness lines and ticks, its value (a
 * click types it; Enter commits, Escape leaves), optional clickable ends and a padlock. Used by a door's, a window's and
 * an opening's temporary dimensions (modules/architecture/TempDimensions.tsx) and by a grid axis's (forum #78,
 * modules/drafting/GridAxisDims.tsx), and by walls', columns' and beams' (viewport/LineTempDims.tsx, decision 733). `pt(t, out)` places a dimension: t along what it measures, `out` px off it.
 */

import { useRef, useState, type PointerEvent as ReactPointerEvent } from 'react';
import type { Vec2 } from '../platform/module';
import { useSession } from '../engine/session';
import { formatLength, parseLength } from '../engine/unitsStore';
import { t } from '../i18n';
import { usePrefs } from '../app/prefs';
import { blurTakes } from '../app/clickOut';
import { readableScreenDeg } from './orientation';
import { useGripDrag } from './gripDrag';

/** How far out from the wall's face (or the opening's head or side) the dimension lines run, px: the nearest wall's first, a neighbouring opening's further out. */
export const ROW_PX = [22, 42];

/** One dimension as drawn: from `a` (its reference) to `b` (the opening's end), `pt(t, out)` the screen point at t, `out` px off the measured line. */
export interface Shown {
  key: string;
  row: 0 | 1;
  a: number;
  b: number;
  pt: (t: number, out: number) => Vec2;
  /** Pieces the line is drawn in (an arc's many). */
  steps: number;
  value: number;
  data: Record<string, string>;
  refTitle?: string;
  cycleRef?: () => void;
  cycleOwn?: () => void;
  commit: (value: number) => Promise<unknown>;
  /** Only read, not typed (a wall's junction row: forum topic 509). */
  readOnly?: boolean;
  permanent?: () => void;
  /**
   * A padlock that keeps a distance (the shell's lines, decision 3848): drawn shut when it does, open when a click would lock it;
   * `lockTitle` says what the click does. Without it, the padlock is the drafting dimension's *make permanent*.
   */
  locked?: boolean;
  lockTitle?: string;
  /** How the value is written and read back (a length in the project's unit unless given: an angle, say). */
  format?: (v: number) => string;
  parse?: (text: string) => number | null;
  /** What a click on the value does, said on hover; the own end's click likewise. */
  valueTitle?: string;
  ownTitle?: string;
  /** A right click on either end's dot (decision 733: the dimension reference's menu), at the window's point clicked. */
  onMenu?: (client: Vec2) => void;
  /**
   * The reference end's dot dragged onto another element (forum topic 421, item 10): `over` the line it would measure to at a
   * point (the overlay's pixels), to highlight, or null; `drop` takes it.
   */
  dragRef?: { over: (p: Vec2) => { a: Vec2; b: Vec2 } | null; drop: (p: Vec2) => void };
}

/** Values closer than this (m, or the unit of an angle) are unchanged. */
const SAME = 1e-6;

/**
 * While something is being dragged (forum topic 509, post 4), the dimensions whose value the drag has not changed: they fade,
 * so the ones it changes stand out. `before` holds each dimension's value from before the drag; one new since is not still.
 */
export function stillKeys(before: ReadonlyMap<string, number>, items: readonly { key: string; value: number }[]): Set<string> {
  const out = new Set<string>();
  for (const d of items) {
    const v = before.get(d.key);
    if (v != null && Math.abs(v - d.value) < SAME) out.add(d.key);
  }
  return out;
}

/** How far (px) a dot moves under the pointer before a press is a drag, not a click. */
const DRAG_PX = 4;

/** A window point in the coordinates of the element's own user space (the overlay's pixels). */
function local(el: Element, x: number, y: number): Vec2 {
  const g = el as SVGGraphicsElement, m = g.getScreenCTM?.();
  if (!m) return { x, y };
  const q = new DOMPoint(x, y).matrixTransform(m.inverse());
  return { x: q.x, y: q.y };
}

/** The dimensions, their ends and values, an input for the one being typed. */
export function Marks({ items, live }: { items: Shown[]; live: boolean }) {
  const [editing, setEditing] = useState<{ key: string; text: string; shown?: string } | null>(null);
  /** Esc or Enter has already settled the box: its blur takes nothing (forum topic 585). */
  const settled = useRef(false);
  const clickOut = usePrefs((p) => p.clickOutAccepts);
  // A reference dot being dragged: where it is and the line it would measure to.
  const [dragging, setDragging] = useState<{ key: string; at: Vec2; line: { a: Vec2; b: Vec2 } | null } | null>(null);
  const dragged = useRef(false);
  // The values before a grip drag began, so that those it leaves alone fade while it lasts (forum topic 509, post 4).
  const moving = useGripDrag((s) => !!s.now);
  const before = useRef<Map<string, number>>(new Map());
  if (!moving) before.current = new Map(items.map((d) => [d.key, d.value]));
  const still = moving ? stillKeys(before.current, items) : null;
  const startDrag = (d: Shown, e: ReactPointerEvent<SVGGElement>) => {
    if (!d.dragRef || e.button !== 0) return;
    const el = e.currentTarget, x0 = e.clientX, y0 = e.clientY;
    dragged.current = false;
    const move = (ev: PointerEvent) => {
      if (!dragged.current && Math.hypot(ev.clientX - x0, ev.clientY - y0) < DRAG_PX) return;
      dragged.current = true;
      const at = local(el, ev.clientX, ev.clientY);
      setDragging({ key: d.key, at, line: d.dragRef!.over(at) });
    };
    const up = (ev: PointerEvent) => {
      window.removeEventListener('pointermove', move);
      window.removeEventListener('pointerup', up);
      setDragging(null);
      if (dragged.current) d.dragRef!.drop(local(el, ev.clientX, ev.clientY));
    };
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', up);
    e.stopPropagation();
  };
  // A drag ends in a click on the dot: not a cycle.
  const click = (f?: () => void) => () => { if (dragged.current) { dragged.current = false; return; } f?.(); };
  const shown = usePrefs((p) => p.tempDimsOn);
  const arrow = usePrefs((p) => p.objectCursor) === 'arrow';
  const hit = live ? { 'data-overlay-hit': true, style: { pointerEvents: 'all' as const, cursor: arrow ? 'default' : 'pointer' } } : {};
  const commit = async (d: Shown, text: string) => {
    const v = d.parse ? d.parse(text) : parseLength(text);
    if (v == null || !(v >= 0)) { useSession.setState({ error: d.parse ? 'Type an angle of zero or more.' : 'Type a distance of zero or more.' }); return; }
    setEditing(null);
    await d.commit(v);
  };
  // Switched off (Preferences, or the palette): no dimension is drawn, so none can be clicked or typed into.
  if (!shown) return null;
  return (
    <>
      {items.map((d) => {
        const line = ROW_PX[d.row];
        const A = d.pt(d.a, line), B = d.pt(d.b, line);
        const pts = Array.from({ length: d.steps + 1 }, (_, i) => d.pt(d.a + ((d.b - d.a) * i) / d.steps, line));
        const mt = (d.a + d.b) / 2, eps = Math.abs(d.b - d.a) / 50 || 1e-3;
        const p0 = d.pt(mt - eps, line), p1 = d.pt(mt + eps, line), pm = d.pt(mt, line);
        const ul = Math.hypot(p1.x - p0.x, p1.y - p0.y) || 1;
        const u = { x: (p1.x - p0.x) / ul, y: (p1.y - p0.y) / ul };
        const po = d.pt(mt, line + 10);
        const ol = Math.hypot(po.x - pm.x, po.y - pm.y) || 1;
        const n = { x: (po.x - pm.x) / ol, y: (po.y - pm.y) / ol };
        const witness = (s: number) => { const p = d.pt(s, 3), q = d.pt(s, line + 4); return `M${p.x} ${p.y}L${q.x} ${q.y}`; };
        // A tick across each end, slanting the same way along the line there.
        const tick = (s: number, p: Vec2) => {
          const q = d.pt(s + eps, line), l = Math.hypot(q.x - p.x, q.y - p.y) || 1, v = { x: (q.x - p.x) / l, y: (q.y - p.y) / l };
          const w = d.pt(s, line + 10), wl = Math.hypot(w.x - p.x, w.y - p.y) || 1, m = { x: (w.x - p.x) / wl, y: (w.y - p.y) / wl };
          return `M${p.x - (v.x + m.x) * 3.5} ${p.y - (v.y + m.y) * 3.5}L${p.x + (v.x + m.x) * 3.5} ${p.y + (v.y + m.y) * 3.5}`;
        };
        const mid = { x: pm.x + n.x * 8, y: pm.y + n.y * 8 };
        // Reading upright, a vertical value from bottom to top (it read top to bottom on a line drawn downwards).
        const angle = readableScreenDeg((Math.atan2(u.y, u.x) * 180) / Math.PI);
        const value = d.format ? d.format(d.value) : formatLength(d.value);
        const half = value.length * 3.4 + 4;
        // The padlock after the value, along the line the way the text reads.
        const rad = (angle * Math.PI) / 180;
        const lock = { x: mid.x + Math.cos(rad) * (half + 9), y: mid.y + Math.sin(rad) * (half + 9) };
        const editingThis = editing?.key === d.key;
        return (
          <g key={d.key} className={`temp-dim row${d.row}${still?.has(d.key) ? ' still' : ''}`} data-dim={d.key} data-still={still ? String(still.has(d.key)) : undefined} {...Object.fromEntries(Object.entries(d.data).map(([k, v]) => [`data-${k}`, v]))} data-value={d.value.toFixed(4)}>
            <path className="temp-dim-line" d={`${witness(d.a)}${witness(d.b)}M${pts.map((p) => `${p.x} ${p.y}`).join('L')}${tick(d.a, A)}${tick(d.b, B)}`} />
            {live && (d.cycleRef || d.dragRef) && (
              <g {...hit} data-end="ref" data-overlay-menu={d.onMenu ? true : undefined} onClick={click(d.cycleRef)} onPointerDown={d.dragRef ? (e) => startDrag(d, e) : undefined} onContextMenu={d.onMenu ? (e) => { e.preventDefault(); d.onMenu!({ x: e.clientX, y: e.clientY }); } : undefined}>
                <circle cx={A.x} cy={A.y} r={8} className="temp-dim-hit" /><circle cx={A.x} cy={A.y} r={3} className="temp-dim-end" />
                <title>{d.refTitle}</title>
              </g>
            )}
            {live && d.cycleOwn && (
              <g {...hit} data-end="own" data-overlay-menu={d.onMenu ? true : undefined} onClick={d.cycleOwn} onContextMenu={d.onMenu ? (e) => { e.preventDefault(); d.onMenu!({ x: e.clientX, y: e.clientY }); } : undefined}>
                <circle cx={B.x} cy={B.y} r={8} className="temp-dim-hit" /><circle cx={B.x} cy={B.y} r={3} className="temp-dim-end own" />
                <title>{d.ownTitle ?? t('Click: measure from the opening\'s edge or its centre')}</title>
              </g>
            )}
            {dragging?.key === d.key && (
              <g className="temp-dim-drag" data-drag-target={dragging.line ? 'true' : 'false'}>
                {dragging.line && <path className="temp-dim-target" d={`M${dragging.line.a.x} ${dragging.line.a.y}L${dragging.line.b.x} ${dragging.line.b.y}`} />}
                <circle cx={dragging.at.x} cy={dragging.at.y} r={3} className="temp-dim-end" />
              </g>
            )}
            {!editingThis && (
              <g {...hit} data-value-hit onClick={live && !d.readOnly ? () => { settled.current = false; setEditing({ key: d.key, text: value, shown: value }); } : undefined}>
                <rect x={mid.x - half} y={mid.y - 8} width={half * 2} height={16} className="temp-dim-hit" transform={`rotate(${angle} ${mid.x} ${mid.y})`} />
                <text x={mid.x} y={mid.y} className="temp-dim-text" transform={`rotate(${angle} ${mid.x} ${mid.y})`}>{value}</text>
                {live && <title>{d.valueTitle ?? t('Click to type the distance: the opening moves to match')}</title>}
              </g>
            )}
            {live && !editingThis && d.permanent && (
              <g {...hit} data-lock data-locked={d.locked == null ? undefined : String(d.locked)} onClick={d.permanent} transform={`translate(${lock.x} ${lock.y})`}>
                <rect x={-7} y={-7} width={14} height={14} className="temp-dim-hit" />
                <path className={`temp-dim-lock${d.locked ? ' locked' : ''}`} d={d.locked === false ? 'M-3.5 -0.5V-3a3.5 3.5 0 0 1 7 0V-2.2M-4.5 -0.5H4.5V5H-4.5Z' : 'M-3.5 -0.5V-3a3.5 3.5 0 0 1 7 0V-0.5M-4.5 -0.5H4.5V5H-4.5Z'} />
                <title>{d.lockTitle ?? t('Make this dimension permanent')}</title>
              </g>
            )}
            {editingThis && (
              <foreignObject x={mid.x - 45} y={mid.y - 12} width={90} height={24} data-overlay-hit style={{ pointerEvents: 'all', overflow: 'visible' }}>
                <input className="temp-dim-input" data-field="temp-dim" autoFocus value={editing.text}
                  onFocus={(e) => e.currentTarget.select()}
                  onChange={(e) => { settled.current = false; setEditing({ key: d.key, text: e.target.value, shown: editing.shown }); }}
                  onBlur={(e) => {
                    // A click outside takes the value with "A click outside an input box accepts it" on (forum topic 585), else lets it go.
                    if (blurTakes({ enabled: clickOut, text: e.currentTarget.value, shown: editing.shown ?? value, dropped: settled.current })) { settled.current = true; void commit(d, e.currentTarget.value).finally(() => setEditing(null)); }
                    else setEditing(null);
                  }}
                  onKeyDown={(e) => {
                    e.stopPropagation();
                    if (e.key === 'Enter') { e.preventDefault(); settled.current = true; void commit(d, editing.text); }
                    else if (e.key === 'Escape') { e.preventDefault(); settled.current = true; setEditing(null); }
                  }} />
              </foreignObject>
            )}
          </g>
        );
      })}
    </>
  );
}
