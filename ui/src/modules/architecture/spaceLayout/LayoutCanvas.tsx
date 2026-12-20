/**
 * The space layout editor's drawing (docs/plan-space-layout.md §1.1, §1.2, §1.6, §1.11; stage 2): one storey's cells coloured by
 * space (outdoor spaces green and hatched), the floor below as a ghost, the boundaries by role in the plan's line styles, the
 * silhouette, names with their areas between lines and targets, locks, the axes; and the gestures, taken by the pointer: Arrange
 * (drag a line to move it, drag a room onto another to swap them, click to select), Cut, Paint and Erase, the segment brush, and
 * Drop. Drawn in screen pixels through `toScreen`, so the same drawing sits in a plan view (over its SVG) and in a notebook cell.
 */

import { useRef, useState } from 'react';
import type { LayoutRead, LayoutSegment, LayoutStorey, XY } from './read';
import { ROLE_STYLE, sidePoints, spaceColor } from './read';
import {
  brushSquare, cut, drop, dropRect, gridOf, moveCut, ownerAt, paint, runOf, segmentAt, setRole, snap, swap,
  type Doc, type EditResult, type P, type Rect, type Role,
} from './edit';

export type Mode = 'arrange' | 'cut' | 'paint' | 'erase' | 'role' | 'drop';
export interface EditorState {
  mode: Mode;
  storey: number;
  /** The space selected (a room clicked, or a programme entry): Paint's room, Lock's, Drop's block. */
  active: string | null;
  /** The segment brush's role; 'default' takes a piece's own role away. */
  role: Role | 'default';
  /** Paint's square (m). */
  brush: number;
  /** The spaces a hovered requirement check lights (stage 4, `LayoutChecks`); null: none. */
  lit?: string[] | null;
}
export const EDITOR_DEFAULTS: EditorState = { mode: 'arrange', storey: 0, active: null, role: 'open', brush: 0.6 };

export interface Frame {
  toScreen: (p: P) => { x: number; y: number };
  toWorld: (x: number, y: number) => P;
  /** Pixels per metre. */
  scale: number;
}

type Live =
  | { kind: 'line'; seg: LayoutSegment; at: number }
  | { kind: 'cut'; a: P; b: P }
  | { kind: 'swap'; from: string; to: string | null; at: P }
  | { kind: 'brush'; squares: Map<string, Rect> }
  | { kind: 'hover'; at: P }
  | null;

const HATCH = 'sl-outdoor-hatch';

/** The interactive drawing of one storey. `onEdit` gets each gesture's result (a new text, or why not). */
export function LayoutCanvas({ read, text, state, setState, frame, onEdit, ghost, readOnly, bounds }: {
  read: LayoutRead;
  text: string;
  state: EditorState;
  setState: (s: Partial<EditorState>) => void;
  frame: Frame;
  onEdit: (r: EditResult) => void;
  /** Adjust's proposal (stage 3): its lines (`ghostLines`, y turned down), dashed over the layout, the moved ones strong. */
  ghost?: { x1: number; y1: number; x2: number; y2: number; moved: boolean }[];
  readOnly?: boolean;
  /** The area that takes the pointer, in screen pixels (the whole plan, or the cell's drawing). */
  bounds: { x: number; y: number; w: number; h: number };
}) {
  const [live, setLive] = useState<Live>(null);
  const svgOf = useRef<SVGSVGElement | null>(null);
  const s = read.storeys[state.storey];
  if (!s) return null;
  const below = state.storey > 0 ? read.storeys[state.storey - 1] : null;
  const doc: Doc = { text, read };
  const px = 1 / frame.scale;     // a pixel in metres
  const locked = new Set(read.locked ?? []);
  const pts = (list: XY[]) => list.map(([x, y]) => { const q = frame.toScreen({ x, y }); return `${q.x},${q.y}`; }).join(' ');
  const rectPts = (r: { x1: number; y1: number; x2: number; y2: number }, k = 1) =>
    pts([[r.x1 / k, r.y1 / k], [r.x2 / k, r.y1 / k], [r.x2 / k, r.y2 / k], [r.x1 / k, r.y2 / k]]);
  const at = (e: { clientX: number; clientY: number }): P => {
    const svg = svgOf.current;
    const m = svg?.getScreenCTM();
    if (!svg || !m) return { x: 0, y: 0 };
    const q = new DOMPoint(e.clientX, e.clientY).matrixTransform(m.inverse());
    return frame.toWorld(q.x, q.y);
  };
  const reach = 12 * px;
  const grid = gridOf(s);
  const ownerOf = (p: P) => ownerAt(grid, { x: Math.round(p.x * 1000), y: Math.round(p.y * 1000) });

  const press = (e: React.PointerEvent<SVGRectElement>) => {
    if (e.button !== 0 || readOnly) return;
    svgOf.current = e.currentTarget.ownerSVGElement;
    e.stopPropagation();
    try { e.currentTarget.setPointerCapture(e.pointerId); } catch { /* not every target captures */ }
    const p0 = at(e);
    const mode = state.mode;
    let current: Live = null;
    const show = (l: Live) => { current = l; setLive(l); };
    if (mode === 'role') {
      const hit = segmentAt(s, p0, reach);
      if (!hit) { onEdit({ error: 'Click on a line between rooms.' }); return; }
      onEdit(setRole(doc, state.storey, hit.seg, state.role === 'default' ? null : state.role, e.shiftKey));
      return;
    }
    if (mode === 'drop') {
      if (!state.active) { onEdit({ error: 'Choose a space in the programme first.' }); return; }
      onEdit(drop(doc, state.storey, state.active, p0));
      setLive(null);
      setState({ mode: 'arrange' });
      return;
    }
    if (mode === 'arrange') {
      const hit = segmentAt(s, p0, reach);
      if (hit && !(hit.seg.low === 'outside' && hit.seg.high === 'outside')) show({ kind: 'line', seg: hit.seg, at: Number.NaN });
      else {
        const id = ownerOf(p0);
        setState({ active: id });
        if (id) show({ kind: 'swap', from: id, to: null, at: p0 });
      }
    } else if (mode === 'cut') show({ kind: 'cut', a: p0, b: p0 });
    else if (mode === 'paint' || mode === 'erase') {
      if (mode === 'paint' && !state.active) { onEdit({ error: 'Choose the room to paint: click it, or pick it in the programme.' }); return; }
      const sq = brushSquare(p0, state.brush, Math.round((read.module ?? 0.1) * 1000));
      show({ kind: 'brush', squares: new Map([[`${sq.x1},${sq.y1}`, sq]]) });
    }
    const move = (ev: PointerEvent) => {
      const p = at(ev);
      const l = current;
      if (!l) return;
      if (l.kind === 'line') {
        const run = runOf(s, l.seg);
        show({ ...l, at: run.dir === 'x' ? p.x : p.y });
      } else if (l.kind === 'cut') show({ ...l, b: p });
      else if (l.kind === 'swap') show({ ...l, to: ownerOf(p), at: p });
      else if (l.kind === 'brush') {
        const sq = brushSquare(p, state.brush, Math.round((read.module ?? 0.1) * 1000));
        const key = `${sq.x1},${sq.y1}`;
        if (!l.squares.has(key)) { const m = new Map(l.squares); m.set(key, sq); show({ ...l, squares: m }); }
      }
    };
    const up = () => {
      window.removeEventListener('pointermove', move, true);
      window.removeEventListener('pointerup', up, true);
      const l = current;
      setLive(null);
      if (!l) return;
      if (l.kind === 'line' && Number.isFinite(l.at)) onEdit(moveCut(doc, state.storey, l.seg, l.at, { reach: reach * 1000 }));
      else if (l.kind === 'cut' && Math.hypot(l.b.x - l.a.x, l.b.y - l.a.y) > 10 * px) {
        // A programme entry chosen and not yet on the storey names the part cut off (select Kitchen, cut it off the living room).
        const newId = state.active && !s.spaces.some((x) => x.id === state.active) ? state.active : undefined;
        onEdit(cut(doc, state.storey, l.a, l.b, { reach: reach * 1000, newId }));
      }
      else if (l.kind === 'swap' && l.to && l.to !== l.from) onEdit(swap(doc, state.storey, l.from, l.to));
      else if (l.kind === 'brush') onEdit(paint(doc, state.storey, mode === 'erase' ? null : state.active, [...l.squares.values()]));
    };
    window.addEventListener('pointermove', move, true);
    window.addEventListener('pointerup', up, true);
  };

  const hover = (e: React.PointerEvent<SVGRectElement>) => {
    if (state.mode !== 'drop' || live?.kind !== undefined && live?.kind !== 'hover') return;
    svgOf.current = e.currentTarget.ownerSVGElement;
    setLive({ kind: 'hover', at: at(e) });
  };

  // ─── The drawing ─────────────────────────────────────────────────────
  const outline = (st: LayoutStorey) => st.silhouette.loops.map((l) => l.points);
  const shownRole = (seg: LayoutSegment) => seg.role;
  const preview: React.ReactNode[] = [];
  if (live?.kind === 'line') {
    const run = runOf(s, live.seg);
    if (Number.isFinite(live.at)) {
      const v = snap(read.axes, run.dir, Math.round(live.at * 1000), Math.round((read.module ?? 0.1) * 1000), reach * 1000).at / 1000;
      const [a, b] = run.dir === 'x' ? [{ x: v, y: run.from / 1000 }, { x: v, y: run.to / 1000 }] : [{ x: run.from / 1000, y: v }, { x: run.to / 1000, y: v }];
      const [qa, qb] = [frame.toScreen(a), frame.toScreen(b)];
      preview.push(<line key="mv" x1={qa.x} y1={qa.y} x2={qb.x} y2={qb.y} className="sl-preview" data-testid="sl-move-preview" />);
      const mid = frame.toScreen({ x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 });
      preview.push(<text key="mvt" x={mid.x + 6} y={mid.y - 6} className="sl-preview-text" data-no-i18n>{`${run.dir} = ${v.toFixed(2)}`}</text>);
    }
  } else if (live?.kind === 'cut') {
    const horizontal = Math.abs(live.b.x - live.a.x) >= Math.abs(live.b.y - live.a.y);
    const dir = horizontal ? 'y' : 'x';
    const v = snap(read.axes, dir, Math.round(((horizontal ? live.a.y + live.b.y : live.a.x + live.b.x) / 2) * 1000), Math.round((read.module ?? 0.1) * 1000), reach * 1000).at / 1000;
    const [qa, qb] = [frame.toScreen(live.a), frame.toScreen(live.b)];
    preview.push(<line key="cs" x1={qa.x} y1={qa.y} x2={qb.x} y2={qb.y} className="sl-stroke" />);
    const [a, b] = horizontal ? [{ x: Math.min(live.a.x, live.b.x), y: v }, { x: Math.max(live.a.x, live.b.x), y: v }] : [{ x: v, y: Math.min(live.a.y, live.b.y) }, { x: v, y: Math.max(live.a.y, live.b.y) }];
    const [sa, sb] = [frame.toScreen(a), frame.toScreen(b)];
    preview.push(<line key="cv" x1={sa.x} y1={sa.y} x2={sb.x} y2={sb.y} className="sl-preview" data-testid="sl-cut-preview" />);
  } else if (live?.kind === 'brush') {
    const fill = state.mode === 'erase' ? '#ffffff' : spaceColor({ id: state.active ?? '', kind: 'room' });
    for (const [k, r] of live.squares) preview.push(<polygon key={k} points={rectPts(r, 1000)} fill={fill} className="sl-brush" />);
  } else if (live?.kind === 'swap' && live.to && live.to !== live.from) {
    const sp = s.spaces.find((x) => x.id === live.to);
    for (const [i, r] of (sp?.rects ?? []).entries()) preview.push(<polygon key={`sw${i}`} points={rectPts({ x1: r[0], y1: r[1], x2: r[2], y2: r[3] })} className="sl-swap-target" />);
  } else if (live?.kind === 'hover' && state.active && state.mode === 'drop') {
    const r = dropRect(doc, state.active, live.at);
    preview.push(<polygon key="drop" points={rectPts(r, 1000)} className="sl-drop" fill={spaceColor({ id: state.active, kind: read.programme?.find((p) => p.id === state.active)?.kind ?? 'room' })} />);
  }

  return (
    <g className={`sl-canvas sl-mode-${state.mode}`} data-testid="space-layout-canvas" data-storey={s.name}>
      <defs>
        <pattern id={HATCH} patternUnits="userSpaceOnUse" width="8" height="8" patternTransform="rotate(45)">
          <line x1="0" y1="0" x2="0" y2="8" stroke="#6aa84f" strokeWidth="1" />
        </pattern>
      </defs>
      {/* What takes the pointer: the whole area, under the drawing (which takes none). */}
      <rect x={bounds.x} y={bounds.y} width={bounds.w} height={bounds.h} fill="transparent" data-overlay-hit style={{ pointerEvents: readOnly || s.shaped ? 'none' : 'all', cursor: cursorOf(state.mode) }}
        onPointerDown={press} onPointerMove={hover} onPointerLeave={() => { if (live?.kind === 'hover') setLive(null); }} data-testid="sl-hit" />
      <g style={{ pointerEvents: 'none' }}>
        {/* The floor below, a ghost under the one drawn (bathrooms and walls stacked). */}
        {below && !below.shaped && below.spaces.flatMap((sp) => sp.rects.map((r, i) => (
          <polygon key={`g${sp.id}${i}`} points={rectPts({ x1: r[0], y1: r[1], x2: r[2], y2: r[3] })} className="sl-ghost" />
        )))}
        {below && outline(below).map((l, i) => <polygon key={`go${i}`} points={pts(l)} className="sl-ghost-outline" />)}
        {read.axes.x.map((a) => { const [p, q] = [frame.toScreen({ x: a.at, y: axisSpan(read, 'y')[0] }), frame.toScreen({ x: a.at, y: axisSpan(read, 'y')[1] })]; return (
          <g key={`ax${a.name}`}><line x1={p.x} y1={p.y} x2={q.x} y2={q.y} className="sl-axis" /><text x={p.x} y={p.y + 14} className="sl-axis-name" textAnchor="middle" data-no-i18n>{a.name}</text></g>); })}
        {read.axes.y.map((a) => { const [p, q] = [frame.toScreen({ x: axisSpan(read, 'x')[0], y: a.at }), frame.toScreen({ x: axisSpan(read, 'x')[1], y: a.at })]; return (
          <g key={`ay${a.name}`}><line x1={p.x} y1={p.y} x2={q.x} y2={q.y} className="sl-axis" /><text x={p.x - 10} y={p.y + 4} className="sl-axis-name" textAnchor="middle" data-no-i18n>{a.name}</text></g>); })}
        {s.shaped && s.spaces.map((sp) => {
          // A shaped storey's space: its rings with their arcs, one path (holes by even-odd).
          const d = (sp.rings ?? []).map((ring) => ring.points.flatMap((p, k) => {
            const q = ring.points[(k + 1) % ring.points.length];
            return sidePoints({ x: p[0], y: p[1] }, { x: q[0], y: q[1] }, ring.rises[k] ?? 0).slice(0, -1);
          }).map((p, k) => `${k ? 'L' : 'M'}${frame.toScreen(p).x},${frame.toScreen(p).y}`).join(' ') + ' Z').join(' ');
          return (
            <g key={`c${sp.id}`}>
              <path d={d} fillRule="evenodd" fill={spaceColor(sp)} className="sl-cell" data-space={sp.id} />
              {sp.kind === 'outdoor' && <path d={d} fillRule="evenodd" fill={`url(#${HATCH})`} />}
            </g>
          );
        })}
        {!s.shaped && s.spaces.flatMap((sp) => sp.rects.map((r, i) => (
          <g key={`c${sp.id}${i}`}>
            <polygon points={rectPts({ x1: r[0], y1: r[1], x2: r[2], y2: r[3] })} fill={spaceColor(sp)} className="sl-cell" data-space={sp.id} />
            {sp.kind === 'outdoor' && <polygon points={rectPts({ x1: r[0], y1: r[1], x2: r[2], y2: r[3] })} fill={`url(#${HATCH})`} />}
          </g>
        )))}
        {state.lit && s.spaces.filter((sp) => state.lit!.includes(sp.id)).flatMap((sp) => sp.outline.map((l, i) => <polygon key={`lit${sp.id}${i}`} points={pts(l)} className="sl-lit" data-lit={sp.id} />))}
        {s.spaces.filter((sp) => sp.id === state.active).flatMap((sp) => sp.outline.map((l, i) => <polygon key={`act${i}`} points={pts(l)} className="sl-active" data-testid="sl-active" />))}
        {(s.below?.terraces ?? []).map((t, i) => <polygon key={`t${i}`} points={pts(t.points)} className="sl-terrace" />)}
        {(s.below?.cantilevers ?? []).map((t, i) => <polygon key={`k${i}`} points={pts(t.points)} className="sl-cantilever" />)}
        {outline(s).map((l, i) => <polygon key={`o${i}`} points={pts(l)} className="sl-silhouette" data-testid="sl-silhouette" />)}
        {s.segments.filter((g) => g.role !== 'none' && g.role !== 'shell').map((g, i) => {
          const st = ROLE_STYLE[shownRole(g)] ?? ROLE_STYLE.partition;
          const [a, b] = [frame.toScreen({ x: g.a[0], y: g.a[1] }), frame.toScreen({ x: g.b[0], y: g.b[1] })];
          if (g.rise) {
            // An arc boundary (a shaped storey's): drawn along its curve.
            const line = sidePoints({ x: g.a[0], y: g.a[1] }, { x: g.b[0], y: g.b[1] }, g.rise).map((p) => frame.toScreen(p)).map((p) => `${p.x},${p.y}`).join(' ');
            return <polyline key={`s${i}`} data-role={g.role} points={line} fill="none" stroke={st.color} strokeWidth={st.width} strokeDasharray={st.dash} />;
          }
          return (
            <g key={`s${i}`} data-role={g.role}>
              {st.double
                ? <><line x1={a.x} y1={a.y} x2={b.x} y2={b.y} stroke={st.color} strokeWidth={st.width + 2.5} /><line x1={a.x} y1={a.y} x2={b.x} y2={b.y} stroke="#fff" strokeWidth={st.width - 0.8} /></>
                : <line x1={a.x} y1={a.y} x2={b.x} y2={b.y} stroke={st.color} strokeWidth={st.width} strokeDasharray={st.dash} strokeLinecap="square" />}
              {g.role === 'railing' && <RailTicks a={a} b={b} color={st.color} />}
              {g.override && <circle cx={(a.x + b.x) / 2} cy={(a.y + b.y) / 2} r={2.2} className="sl-override" />}
            </g>
          );
        })}
        {s.spaces.map((sp) => {
          const q = frame.toScreen({ x: sp.seed[0], y: sp.seed[1] });
          const target = sp.target ? ` / ${sp.target}` : '';
          return (
            <g key={`n${sp.id}`} className="sl-label">
              <text x={q.x} y={q.y - 2} textAnchor="middle" className="sl-name" data-no-i18n>{sp.name}</text>
              {locked.has(sp.id) && <LockMark x={q.x} y={q.y - 24} />}
              <text x={q.x} y={q.y + 11} textAnchor="middle" className="sl-area" data-no-i18n>{`${sp.area.toFixed(1)}${target} m²`}</text>
            </g>
          );
        })}
        {ghost?.map((g, i) => {
          const [a, b] = [frame.toScreen({ x: g.x1, y: -g.y1 }), frame.toScreen({ x: g.x2, y: -g.y2 })];
          return <line key={`gh${i}`} x1={a.x} y1={a.y} x2={b.x} y2={b.y} className={`sl-proposal${g.moved ? ' moved' : ''}`} data-ghost={g.moved ? 'moved' : 'same'} />;
        })}
        {preview}
      </g>
    </g>
  );
}

/** A small padlock over a locked space's name. */
function LockMark({ x, y }: { x: number; y: number }) {
  return (
    <g className="sl-lock" transform={`translate(${x - 5} ${y})`} data-testid="sl-lock">
      <path d="M2 5 V3.5 a3 3 0 0 1 6 0 V5" fill="none" strokeWidth="1.4" />
      <rect x="0.5" y="5" width="9" height="7" rx="1.2" />
    </g>
  );
}

function RailTicks({ a, b, color }: { a: { x: number; y: number }; b: { x: number; y: number }; color: string }) {
  const len = Math.hypot(b.x - a.x, b.y - a.y);
  if (len < 8) return null;
  const [ux, uy] = [(b.x - a.x) / len, (b.y - a.y) / len];
  const ticks = [];
  for (let d = 4; d < len; d += 8) ticks.push(<line key={d} x1={a.x + ux * d} y1={a.y + uy * d} x2={a.x + ux * d - uy * 4} y2={a.y + uy * d + ux * 4} stroke={color} strokeWidth={1} />);
  return <>{ticks}</>;
}

/** Where the axes' lines are drawn: a little past the layout's extent each way. */
function axisSpan(read: LayoutRead, dir: 'x' | 'y'): [number, number] {
  const v = [...read.axes[dir].map((a) => a.at), ...read.storeys.flatMap((s) => s.spaces.flatMap((sp) => sp.rects.flatMap((r) => (dir === 'x' ? [r[0], r[2]] : [r[1], r[3]]))))];
  if (!v.length) return [0, 1];
  return [Math.min(...v) - 1.2, Math.max(...v) + 1.2];
}

const cursorOf = (m: Mode) => (m === 'cut' ? 'crosshair' : m === 'paint' || m === 'erase' ? 'cell' : m === 'role' ? 'pointer' : m === 'drop' ? 'copy' : 'default');

/** The extent of a read layout (all storeys and axes), metres: [x0, y0, x1, y1]. */
export function extentOf(read: LayoutRead): [number, number, number, number] {
  const xs = [...read.axes.x.map((a) => a.at), ...read.storeys.flatMap((s) => s.spaces.flatMap((sp) => sp.rects.flatMap((r) => [r[0], r[2]])))];
  const ys = [...read.axes.y.map((a) => a.at), ...read.storeys.flatMap((s) => s.spaces.flatMap((sp) => sp.rects.flatMap((r) => [r[1], r[3]])))];
  if (!xs.length || !ys.length) return [0, 0, 10, 8];
  return [Math.min(...xs), Math.min(...ys), Math.max(...xs), Math.max(...ys)];
}
