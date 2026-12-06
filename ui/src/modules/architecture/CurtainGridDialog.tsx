/**
 * A curtain wall's grid in elevation (forum topic 380, decision 1175, docs/plan-curtain-unlock.md stage 1): "generate, then
 * unlock". Its lines as its type's rules lay them; unlocked (the whole wall, or the line or cells chosen), a line is dragged by its
 * handle (under the wall for a line along, beside it for a line up), cells are merged and split, a division is added in a cell or
 * across the wall, a line is removed or given back to its rule. The edits are kept from the edge each was nearer, so a longer or
 * higher wall keeps them and lays the rest again; one that cannot stand waits and is listed. Each change is one undo step; the
 * cells keep their panel types, doors and windows (Panels, doors and windows…) by their keys.
 */

import { backdropClose } from '../../shell/Dialog';
import { useEffect, useRef, useState } from 'react';
import { Combine, Lock, LockOpen, Minus, Plus, RotateCcw, SplitSquareHorizontal, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { LengthField } from '../../shell/cells';
import { lengthText } from '../../engine/unitsStore';
import { PendingDialog } from '../core/PendingDialog';

interface Line { at: number; label: string; kind: 'edge' | 'rule' | 'moved' | 'added' }
interface Cell { key: string; i0: number; i1: number; j0: number; j1: number; merged: boolean; x0: number; x1: number; z0: number; z1: number }
export interface GridData { length: number; height: number; profiled: boolean; unlocked: boolean; unlock: string[]; u: Line[]; v: Line[]; cells: Cell[]; edits: boolean; waiting: string[];
  /** Decision 1227: the member segments left out with their cells kept apart (mullion:line:row, transom:bay:level), and the corners joined over the end mullion. */
  open?: string[]; corners?: string[] }

/** The corners whose bottom or top member may run over the end mullion (decision 1227), with their labels. */
export const CORNERS: [string, string][] = [['startBottom', 'Start, bottom'], ['startTop', 'Start, top'], ['endBottom', 'End, bottom'], ['endTop', 'End, top']];

/** Where a segment left out lies on the board (wall metres): a transom's along its bay at its level, a mullion's up its row on its line; null when its lines are gone. */
export function openSegment(key: string, u: Line[], v: Line[]): { x0: number; x1: number; z0: number; z1: number } | null {
  const [kind, a, b] = key.split(':');
  const ui = u.findIndex((l) => l.label === a), vi = v.findIndex((l) => l.label === b);
  if (ui < 0 || vi < 0) return null;
  if (kind === 'transom') return ui + 1 < u.length ? { x0: u[ui].at, x1: u[ui + 1].at, z0: v[vi].at, z1: v[vi].at } : null;
  return vi + 1 < v.length ? { x0: u[ui].at, x1: u[ui].at, z0: v[vi].at, z1: v[vi + 1].at } : null;
}

/** Where a line is dropped, from where it was and the drag on the board (pixels over the board's scale), to the millimetre. */
export function dropped(at: number, dragPx: number, scale: number): number {
  return Math.round((at + dragPx / scale) * 1000) / 1000;
}

/** The keys a choice unlocks alone: its cells, and its line as `u:3` / `v:a1` (a line along's mullion too). */
export function unlockKeys(cells: string[], line: { dir: 'u' | 'v'; label: string } | null): string[] {
  return [...cells, ...(line ? [`${line.dir}:${line.label}`, ...(line.dir === 'u' ? [`mullion:${line.label}`] : [])] : [])];
}

const COLOURS: Record<Line['kind'], string> = { edge: '#1e2a3a', rule: '#5b6b7c', moved: '#c2410c', added: '#2f7f7a' };

export function CurtainGridDialog() {
  const id = useUi((s) => s.selection);
  const wall = useSession((s) => (id ? s.nodes.get(id) : undefined));
  const version = useSession((s) => s.version);
  const close = () => useUi.setState({ dialog: null });
  const [data, setData] = useState<GridData | null>(null);
  const [cells, setCells] = useState<Set<string>>(new Set());
  const [line, setLine] = useState<{ dir: 'u' | 'v'; label: string } | null>(null);
  const [drag, setDrag] = useState<{ dir: 'u' | 'v'; label: string; at: number; from: number; px: number } | null>(null);
  const [alongAt, setAlongAt] = useState(1);
  const [upAt, setUpAt] = useState(1);
  const svg = useRef<SVGSVGElement>(null);

  useEffect(() => {
    if (!id) return;
    let live = true;
    void query<GridData>('architecture.curtainGrid', { id }).then((r) => { if (live && r) setData(r); });
    return () => { live = false; };
  }, [id, version]);

  if (!wall || wall.type !== 'IfcCurtainWall' || !data) return <PendingDialog title="Curtain wall grid" />;

  const W = 560, H = 300, pad = 26;
  const k = Math.min((W - 2 * pad) / Math.max(data.length, 0.1), (H - 2 * pad) / Math.max(data.height, 0.1));
  const sx = (x: number) => pad + x * k, sy = (z: number) => H - pad - z * k;
  const chosen = data.cells.filter((c) => cells.has(c.key));
  const run = (command: string, args: Record<string, unknown>) => execute(command, { id: wall.id, ...args });
  const pick = (key: string, e: React.MouseEvent) => {
    const more = e.shiftKey || e.ctrlKey || e.metaKey;
    setLine(null);
    setCells((cur) => { const next = new Set(more ? cur : []); if (cur.has(key) && more) next.delete(key); else next.add(key); return next; });
  };
  const pointer = (e: React.PointerEvent) => {
    const r = svg.current?.getBoundingClientRect();
    return r ? { x: (e.clientX - r.left) * (W / r.width), y: (e.clientY - r.top) * (H / r.height) } : { x: 0, y: 0 };
  };
  const grab = (dir: 'u' | 'v', l: Line, e: React.PointerEvent) => {
    e.stopPropagation();
    (e.target as Element).setPointerCapture?.(e.pointerId);
    const p = pointer(e);
    setLine({ dir, label: l.label });
    setCells(new Set());
    setDrag({ dir, label: l.label, at: l.at, from: dir === 'u' ? p.x : p.y, px: 0 });
  };
  const move = (e: React.PointerEvent) => {
    if (!drag) return;
    const p = pointer(e);
    setDrag({ ...drag, px: drag.dir === 'u' ? p.x - drag.from : drag.from - p.y });
  };
  const drop = () => {
    if (!drag) return;
    const to = dropped(drag.at, drag.px, k);
    setDrag(null);
    if (Math.abs(drag.px) > 2) void run('architecture.moveCurtainGridLine', { dir: drag.dir, line: drag.label, at: to });
  };
  const locked = !data.unlocked;
  const lineNow = (dir: 'u' | 'v', l: Line) => (drag && drag.dir === dir && drag.label === l.label ? dropped(drag.at, drag.px, k) : l.at);
  const first = chosen[0];
  const chosenLine = line ? (line.dir === 'u' ? data.u : data.v).find((l) => l.label === line.label) : undefined;
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" role="dialog" aria-label="Curtain wall grid" data-testid="curtain-grid" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Curtain wall grid · <span data-no-i18n>{wall.name}</span></span><button type="button" className="icon" onClick={close} title="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">The grid follows its type until you unlock it. Unlocked, drag a line by its handle (under the wall along it, beside it up it), click cells (Shift or Ctrl/⌘ adds more) to merge or split them, or add a division. Your edits stay when the wall gets longer or higher; the rest is laid again by the type.</p>
          <div className="row wrap" style={{ gap: 6, margin: '4px 0' }}>
            <button type="button" className={`btn small${data.unlocked ? ' on' : ''}`} data-action="grid-lock" aria-pressed={data.unlocked} onClick={() => void run('architecture.setCurtainGridLock', { unlocked: locked })}>
              {data.unlocked ? <LockOpen size={13} /> : <Lock size={13} />}{data.unlocked ? 'Unlocked: lock again' : 'Unlock the whole grid'}
            </button>
            <button type="button" className="btn small" data-action="grid-unlock-chosen" disabled={!data.unlocked && !chosen.length && !line} title="Unlock only the cells and the line chosen"
              onClick={() => void run('architecture.setCurtainGridLock', { keys: unlockKeys(chosen.map((c) => c.key), line) })}>Unlock the chosen</button>
            {data.edits && <button type="button" className="btn small" data-action="grid-reset" onClick={() => void execute('architecture.resetCurtainGrid', { ids: [wall.id] })}><RotateCcw size={13} />Reset grid</button>}
          </div>
          <svg ref={svg} viewBox={`0 0 ${W} ${H}`} width={W} height={H} className="wall-profile-svg" aria-label="Elevation" onPointerMove={move} onPointerUp={drop} onPointerLeave={drop}>
            {data.cells.map((c) => (
              <rect key={c.key} x={sx(c.x0)} y={sy(c.z1)} width={Math.max(2, (c.x1 - c.x0) * k)} height={Math.max(2, (c.z1 - c.z0) * k)}
                fill={cells.has(c.key) ? 'var(--accent)' : c.merged ? '#2f7f7a' : '#bcd7ee'} fillOpacity={cells.has(c.key) ? 0.45 : c.merged ? 0.25 : 0.5}
                stroke="#1e2a3a" strokeWidth={1.4} style={{ cursor: 'pointer' }} data-cell={c.key} onClick={(e) => pick(c.key, e)}>
                <title>{c.key}</title>
              </rect>
            ))}
            {data.u.map((l) => l.kind !== 'edge' && (
              <g key={`u${l.label}`} data-line={`u:${l.label}`}>
                <line x1={sx(lineNow('u', l))} x2={sx(lineNow('u', l))} y1={sy(0)} y2={sy(data.height)} stroke={COLOURS[l.kind]} strokeDasharray="3 3" strokeWidth={line?.dir === 'u' && line.label === l.label ? 2 : 0.8} pointerEvents="none" />
                <polygon points={`${sx(lineNow('u', l))},${sy(0) + 3} ${sx(lineNow('u', l)) - 6},${sy(0) + 15} ${sx(lineNow('u', l)) + 6},${sy(0) + 15}`} fill={COLOURS[l.kind]} style={{ cursor: locked ? 'not-allowed' : 'ew-resize' }}
                  onPointerDown={(e) => grab('u', l, e)}><title>{`${l.label} · ${lengthText(l.at)}`}</title></polygon>
              </g>
            ))}
            {data.v.map((l) => l.kind !== 'edge' && (
              <g key={`v${l.label}`} data-line={`v:${l.label}`}>
                <line x1={sx(0)} x2={sx(data.length)} y1={sy(lineNow('v', l))} y2={sy(lineNow('v', l))} stroke={COLOURS[l.kind]} strokeDasharray="3 3" strokeWidth={line?.dir === 'v' && line.label === l.label ? 2 : 0.8} pointerEvents="none" />
                <polygon points={`${sx(0) - 3},${sy(lineNow('v', l))} ${sx(0) - 15},${sy(lineNow('v', l)) - 6} ${sx(0) - 15},${sy(lineNow('v', l)) + 6}`} fill={COLOURS[l.kind]} style={{ cursor: locked ? 'not-allowed' : 'ns-resize' }}
                  onPointerDown={(e) => grab('v', l, e)}><title>{`${l.label} · ${lengthText(l.at)}`}</title></polygon>
              </g>
            ))}
            {(data.open ?? []).map((key) => {
              const seg = openSegment(key, data.u, data.v);
              return seg && <line key={`open-${key}`} data-open={key} x1={sx(seg.x0)} x2={sx(seg.x1)} y1={sy(seg.z0)} y2={sy(seg.z1)} stroke="#ffffff" strokeWidth={2.4} strokeDasharray="5 3" pointerEvents="none"><title>No member here: the cells either side kept apart</title></line>;
            })}
            {drag && <text x={W / 2} y={14} textAnchor="middle" fontSize={12} fill="var(--accent)" data-no-i18n>{lengthText(dropped(drag.at, drag.px, k))}</text>}
          </svg>
          <div className="row wrap" style={{ gap: 6, margin: '6px 0' }}>
            <span className="muted small">
              {first ? <><span data-no-i18n>{chosen.length}</span> <span>chosen</span> · <span data-no-i18n>{first.key}</span></> : chosenLine ? <><span>Line</span> <span data-no-i18n>{line!.dir}:{chosenLine.label} · {lengthText(chosenLine.at)}</span></> : <span>Choose cells or a line.</span>}
            </span>
          </div>
          <div className="row wrap" style={{ gap: 6 }}>
            <button type="button" className="btn small" data-action="grid-merge" disabled={chosen.length < 2} onClick={() => void run('architecture.mergeCurtainCells', { keys: chosen.map((c) => c.key) }).then(() => setCells(new Set()))}><Combine size={13} />Merge</button>
            <button type="button" className="btn small" data-action="grid-split" disabled={!chosen.some((c) => c.merged)} onClick={() => void run('architecture.splitCurtainCells', { keys: chosen.filter((c) => c.merged).map((c) => c.key) })}><SplitSquareHorizontal size={13} />Split</button>
            <button type="button" className="btn small" data-action="grid-leave-out" disabled={chosen.length < 2} title="The members between the chosen cells left out, the cells kept apart: each panel runs to the grid line"
              onClick={() => void run('architecture.setCurtainSegments', { keys: chosen.map((c) => c.key) })}><Minus size={13} />Leave out the members</button>
            <button type="button" className="btn small" data-action="grid-put-back" disabled={chosen.length < 2 || !(data.open ?? []).length}
              onClick={() => void run('architecture.setCurtainSegments', { keys: chosen.map((c) => c.key), open: false })}><Plus size={13} />Put the members back</button>
            <button type="button" className="btn small" data-action="grid-divide-along" disabled={chosen.length !== 1 || data.profiled} title="A mullion through the middle of the chosen cell, in that cell only"
              onClick={() => void run('architecture.addCurtainGridLine', { dir: 'u', at: (first.x0 + first.x1) / 2, cell: first.key })}><Plus size={13} />Divide side by side</button>
            <button type="button" className="btn small" data-action="grid-divide-up" disabled={chosen.length !== 1} title="A transom through the middle of the chosen cell, in that cell only"
              onClick={() => void run('architecture.addCurtainGridLine', { dir: 'v', at: (first.z0 + first.z1) / 2, cell: first.key })}><Plus size={13} />Divide top and bottom</button>
            <button type="button" className="btn small" data-action="grid-remove-line" disabled={!chosenLine} onClick={() => { void run('architecture.removeCurtainGridLine', { dir: line!.dir, line: line!.label }); setLine(null); }}><Minus size={13} />Remove the line</button>
            {chosenLine?.kind === 'moved' && <button type="button" className="btn small" onClick={() => void execute('architecture.resetCurtainGrid', { ids: [wall.id], dir: line!.dir, line: line!.label })}><RotateCcw size={13} />Back to its rule</button>}
          </div>
          <div className="row wrap" style={{ gap: 6, marginTop: 6, alignItems: 'center' }}>
            <span className="eyebrow">Through the whole wall</span>
            <LengthField metres={alongAt} testId="grid-along-at" style={{ width: 80 }} title="From the curtain wall's start" onCommit={(m) => { if (m != null) setAlongAt(m); }} />
            <button type="button" className="btn small" data-action="grid-add-along" disabled={locked || data.profiled} onClick={() => void run('architecture.addCurtainGridLine', { dir: 'u', at: alongAt })}><Plus size={13} />Mullion line</button>
            <LengthField metres={upAt} testId="grid-up-at" style={{ width: 80 }} title="From the curtain wall's base" onCommit={(m) => { if (m != null) setUpAt(m); }} />
            <button type="button" className="btn small" data-action="grid-add-up" disabled={locked} onClick={() => void run('architecture.addCurtainGridLine', { dir: 'v', at: upAt })}><Plus size={13} />Transom line</button>
          </div>
          <div className="row wrap" style={{ gap: 8, marginTop: 6, alignItems: 'center' }} title="Checked: the bottom or top member runs over the end mullion to its grid line, and the mullion stops at it">
            <span className="eyebrow">Corners joined over the end mullion</span>
            {CORNERS.map(([corner, label]) => (
              <label key={corner} className="check small"><input type="checkbox" data-corner={corner} checked={(data.corners ?? []).includes(corner)}
                onChange={(e) => void execute('architecture.setCurtainCorners', { ids: [wall.id], corners: CORNERS.map(([c]) => c).filter((c) => (c === corner ? e.target.checked : (data.corners ?? []).includes(c))) })} /><span>{label}</span></label>
            ))}
          </div>
          {data.waiting.length > 0 && (
            <div className="warn small" style={{ marginTop: 6 }} data-testid="grid-waiting">
              <div>Edits that wait for their line:</div>
              {data.waiting.map((w, i) => <div key={i} data-no-i18n>{w}</div>)}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
