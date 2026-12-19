/**
 * The ideation board's view (a pane of its own, fetched the first time it opens): rooms sketched as polygons by clicks, sticky
 * notes, decision cards and steps, connectors between them; moved, renamed, deleted; and Build shell, which sends the rooms to
 * the one Shell through the engine. Everything drawn comes from `ideation.read` (areas, the outline, who touches whom): the
 * view keeps only the gesture in progress.
 */

import { useCallback, useEffect, useMemo, useRef, useState, type PointerEvent as ReactPointerEvent } from 'react';
import { ArrowRightLeft, Building2, ClipboardCopy, Hand, Maximize, MousePointer2, Pentagon, Plus, StickyNote, Trash2, Workflow, Gavel } from 'lucide-react';
import { useSession } from '../../engine/session';
import {
  addCell, addNote, buildShell, clearLog, connect, copyContext, deleteBoard, fit, moveItems, NOTE_H, NOTE_W, newBoard, openBoard, projectBoards,
  readBoard, readLog, removeItems, setLog, snapPoint, toModel, toScreen, updateBoard, updateCell, updateNote, useIdeation,
  type Frame, type IdeationNote, type IdeationRead, type LogEntry, type Pt,
} from './store';
import './ideation.css';

type Tool = 'select' | 'pan' | 'cell' | 'note' | 'decision' | 'logicNode' | 'connect';

const FUNCTIONS = ['Living', 'Kitchen', 'Dining', 'Bedroom', 'Bathroom', 'WC', 'Hall', 'Corridor', 'Office', 'Storage', 'Stair', 'terrace', 'balcony', 'loggia', 'porch'];
const LINK_KINDS: [string, string][] = [['adjacency', 'Next to'], ['flow', 'Door between'], ['dependency', 'Depends on'], ['decision', 'Decision']];
const STATUSES = ['draft', 'proposed', 'approved', 'locked'];

export function IdeationView() {
  const nodes = useSession((s) => s.nodes);
  const version = useSession((s) => s.version);
  const boardId = useIdeation((s) => s.boardId);
  const boards = useMemo(() => projectBoards(nodes), [nodes]);
  const id = boardId && boards.some((b) => b.id === boardId) ? boardId : boards[0]?.id ?? null;

  const [board, setBoard] = useState<IdeationRead | null>(null);
  const [log, setLogEntries] = useState<LogEntry[]>([]);
  const [tool, setTool] = useState<Tool>('select');
  const [linkKind, setLinkKind] = useState('adjacency');
  const [selected, setSelected] = useState<string | null>(null);
  const [draft, setDraft] = useState<Pt[]>([]);
  const [hover, setHover] = useState<Pt | null>(null);
  const [connectFrom, setConnectFrom] = useState<string | null>(null);
  const [drag, setDrag] = useState<{ id: string; from: Pt; by: Pt } | null>(null);
  const [pan, setPan] = useState<{ x: number; y: number; frame: Frame } | null>(null);
  const [frame, setFrame] = useState<Frame | null>(null);
  const [size, setSize] = useState({ w: 800, h: 600 });
  const box = useRef<HTMLDivElement>(null);

  // The board read again after every change of the model (the engine's answer is what is drawn).
  useEffect(() => {
    let live = true;
    if (!id) { setBoard(null); return; }
    void readBoard(id).then((r) => { if (live) setBoard(r); });
    void readLog(id).then((r) => { if (live) setLogEntries(r?.entries ?? []); });
    return () => { live = false; };
  }, [id, version]);

  useEffect(() => {
    const el = box.current;
    if (!el) return;
    const ro = new ResizeObserver(() => setSize({ w: el.clientWidth, h: el.clientHeight }));
    ro.observe(el);
    return () => ro.disconnect();
  }, []);

  const corners = useMemo<Pt[]>(() => board?.cells.flatMap((c) => c.polygon) ?? [], [board]);
  const fitAll = useCallback(() => {
    const pts = [...corners, ...(board?.notes.flatMap((n) => [n.at, [n.at[0] + NOTE_W, n.at[1] + NOTE_H] as Pt]) ?? [])];
    setFrame(fit(pts, size.w, size.h));
  }, [corners, board, size]);
  // The first view of a board fits it.
  const fitted = useRef<string | null>(null);
  useEffect(() => { if (board && fitted.current !== board.id && size.w > 0) { fitted.current = board.id; fitAll(); } }, [board, size, fitAll]);

  const f = frame ?? fit([], size.w, size.h);
  const local = (e: { clientX: number; clientY: number }): Pt => {
    const r = box.current!.getBoundingClientRect();
    return toModel(f, e.clientX - r.left, e.clientY - r.top);
  };
  const reach = 12 / f.scale;

  const finishCell = useCallback(async () => {
    if (!id || draft.length < 3) { setDraft([]); return; }
    await addCell(id, draft);
    setDraft([]);
  }, [id, draft]);

  const cancel = () => { setDraft([]); setConnectFrom(null); setDrag(null); };

  const onKey = (e: React.KeyboardEvent) => {
    e.stopPropagation();
    if ((e.target as HTMLElement).closest('input, textarea, select')) return;
    if (e.key === 'Escape') { cancel(); setTool('select'); }
    else if (e.key === 'Enter' && tool === 'cell') void finishCell();
    else if (e.key === 'Backspace' && tool === 'cell' && draft.length > 0) setDraft(draft.slice(0, -1));
    else if ((e.key === 'Delete' || e.key === 'Backspace') && selected) { void removeItems([selected]); setSelected(null); }
    else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z') return;
  };

  const itemAt = (target: EventTarget): string | null => (target as Element).closest('[data-item]')?.getAttribute('data-item') ?? null;

  const onDown = (e: ReactPointerEvent<SVGSVGElement>) => {
    box.current?.focus();
    const p = local(e);
    const item = itemAt(e.target);
    if (e.button === 1 || tool === 'pan' || (tool === 'select' && !item && e.button === 0)) {
      setPan({ x: e.clientX, y: e.clientY, frame: f });
      if (tool === 'select' && !item) setSelected(null);
      (e.target as Element).setPointerCapture?.(e.pointerId);
      return;
    }
    if (e.button !== 0 || !id) return;
    if (tool === 'cell') {
      const q = snapPoint(p, [...corners, ...draft], reach);
      if (draft.length >= 3 && Math.hypot(q[0] - draft[0]![0], q[1] - draft[0]![1]) < 1e-6) { void finishCell(); return; }
      if (e.detail >= 2) { void finishCell(); return; }
      setDraft([...draft, q]);
      return;
    }
    if (tool === 'note' || tool === 'decision' || tool === 'logicNode') {
      void addNote(id, snapPoint(p, [], 0), tool);
      setTool('select');
      return;
    }
    if (tool === 'connect') {
      if (!item) { setConnectFrom(null); return; }
      if (!connectFrom) { setConnectFrom(item); return; }
      if (item !== connectFrom) void connect(connectFrom, item, linkKind);
      setConnectFrom(null);
      return;
    }
    if (tool === 'select' && item) {
      setSelected(item);
      const isLink = board?.links.some((l) => l.id === item);
      if (!isLink) { setDrag({ id: item, from: p, by: [0, 0] }); (e.target as Element).setPointerCapture?.(e.pointerId); }
    }
  };

  const onMove = (e: ReactPointerEvent<SVGSVGElement>) => {
    if (pan) {
      setFrame({ ...pan.frame, ox: pan.frame.ox + e.clientX - pan.x, oy: pan.frame.oy + e.clientY - pan.y });
      return;
    }
    const p = local(e);
    if (drag) {
      const raw: Pt = [p[0] - drag.from[0], p[1] - drag.from[1]];
      setDrag({ ...drag, by: [Math.round(raw[0] * 10) / 10, Math.round(raw[1] * 10) / 10] });
      return;
    }
    if (tool === 'cell') setHover(snapPoint(p, [...corners, ...draft], reach));
  };

  const onUp = () => {
    if (pan) { setPan(null); return; }
    if (drag) {
      const { id: moved, by } = drag;
      setDrag(null);
      if (Math.abs(by[0]) > 1e-9 || Math.abs(by[1]) > 1e-9) void moveItems([moved], by);
    }
  };

  const onWheel = (e: React.WheelEvent) => {
    const r = box.current!.getBoundingClientRect();
    const [x, y] = [e.clientX - r.left, e.clientY - r.top];
    const k = Math.exp(-e.deltaY * 0.0015);
    const scale = Math.max(2, Math.min(400, f.scale * k));
    const m = toModel(f, x, y);
    setFrame({ scale, ox: x - m[0] * scale, oy: y + m[1] * scale });
  };

  if (!id) {
    return (
      <div className="ideation-empty" data-testid="ideation-view">
        <p className="muted">No ideation board yet: sketch the rooms, notes and decisions of a house, then build its shell.</p>
        <button type="button" className="btn" onClick={() => void newBoard().then(openBoard)}><Plus size={14} />New ideation board</button>
      </div>
    );
  }

  const offset = (itemId: string): Pt => (drag && drag.id === itemId ? drag.by : [0, 0]);
  const centre = (itemId: string): Pt | null => {
    const c = board?.cells.find((x) => x.id === itemId);
    if (c) { const o = offset(c.id); return [c.centroid[0] + o[0], c.centroid[1] + o[1]]; }
    const n = board?.notes.find((x) => x.id === itemId);
    if (n) { const o = offset(n.id); return [n.at[0] + NOTE_W / 2 + o[0], n.at[1] + NOTE_H / 2 + o[1]]; }
    return null;
  };
  const S = (p: Pt) => toScreen(f, p);
  const path = (pts: Pt[], o: Pt = [0, 0]) => pts.map((p, i) => { const [x, y] = S([p[0] + o[0], p[1] + o[1]]); return `${i ? 'L' : 'M'}${x.toFixed(1)},${y.toFixed(1)}`; }).join(' ');
  const gridStep = f.scale >= 20 ? 1 : f.scale >= 6 ? 5 : 10;
  const sel = selected ? board?.cells.find((c) => c.id === selected) ?? board?.notes.find((n) => n.id === selected) ?? board?.links.find((l) => l.id === selected) ?? null : null;

  const tools: [Tool, string, JSX.Element][] = [
    ['select', 'Select and move', <MousePointer2 size={15} key="s" />],
    ['pan', 'Pan', <Hand size={15} key="p" />],
    ['cell', 'Room: click its corners, double-click or Enter to close', <Pentagon size={15} key="c" />],
    ['note', 'Note', <StickyNote size={15} key="n" />],
    ['decision', 'Decision', <Gavel size={15} key="d" />],
    ['logicNode', 'Step', <Workflow size={15} key="l" />],
    ['connect', 'Connect: click two items', <ArrowRightLeft size={15} key="k" />],
  ];

  return (
    <div className="ideation" data-testid="ideation-view">
      <div className="ideation-bar">
        <select className="mini-select" value={id} aria-label="Ideation board" data-ideation-board onChange={(e) => openBoard(e.target.value)}>
          {boards.map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}
        </select>
        <button type="button" className="icon" title="New ideation board" onClick={() => void newBoard().then((b) => { if (b) { fitted.current = null; openBoard(b); } })}><Plus size={15} /></button>
        <span className="ideation-sep" />
        {tools.map(([t, label, icon]) => (
          <button key={t} type="button" className={`icon${tool === t ? ' on' : ''}`} title={label} aria-pressed={tool === t} data-ideation-tool={t}
            onClick={() => { cancel(); setTool(t); }}>{icon}</button>
        ))}
        {tool === 'connect' && (
          <select className="mini-select" value={linkKind} aria-label="Connector kind" data-ideation-link-kind onChange={(e) => setLinkKind(e.target.value)}>
            {LINK_KINDS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
          </select>
        )}
        <button type="button" className="icon" title="Delete the selected item" disabled={!selected} onClick={() => { if (selected) void removeItems([selected]); setSelected(null); }}><Trash2 size={15} /></button>
        <button type="button" className="icon" title="Fit the board" onClick={fitAll}><Maximize size={15} /></button>
        <span className="ideation-sep" />
        <span className="muted small" data-ideation-summary>
          {board ? `${board.complex.cellCount} · ${board.complex.totalArea.toFixed(1)} m²` : ''}
        </span>
        <span className="ideation-grow" />
        <button type="button" className="btn" title="Copy a summary of the board for an assistant" onClick={() => void copyContext(id)}><ClipboardCopy size={14} />Copy summary</button>
        <button type="button" className="btn primary" data-ideation-build title="Build the shell from the rooms: its body, walls and rooms, one undo step"
          disabled={!board || board.cells.length === 0} onClick={() => void buildShell(id, board?.storeyId ?? null)}><Building2 size={14} />{board?.shellId ? 'Update shell' : 'Build shell'}</button>
      </div>
      <div className="ideation-main">
        <div className="ideation-canvas" ref={box} tabIndex={0} onKeyDown={onKey} onWheel={onWheel}>
          <svg width={size.w} height={size.h} onPointerDown={onDown} onPointerMove={onMove} onPointerUp={onUp} onPointerLeave={() => setHover(null)}
            className={`ideation-svg tool-${tool}`} data-frame={`${f.scale} ${f.ox} ${f.oy}`}>
            <defs>
              <marker id="ideation-arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" className="ideation-arrow" /></marker>
            </defs>
            <Grid f={f} w={size.w} h={size.h} step={gridStep} />
            {board?.cells.map((c) => {
              const o = offset(c.id);
              const [cx, cy] = S([c.centroid[0] + o[0], c.centroid[1] + o[1]]);
              return (
                <g key={c.id} data-item={c.id} className={`ideation-cell${selected === c.id ? ' on' : ''}${connectFrom === c.id ? ' from' : ''}`}>
                  <path d={`${path(c.polygon, o)} Z`} style={{ fill: c.color ?? undefined }} />
                  <text x={cx} y={cy - 4} className="ideation-cell-name" data-no-i18n="">{c.name}</text>
                  <text x={cx} y={cy + 12} className="ideation-cell-area" data-no-i18n="">{`${c.area.toFixed(1)} m²`}</text>
                </g>
              );
            })}
            {!drag && board?.complex.outline.map((s, i) => <path key={`o${i}`} d={path([s.a, s.b])} className="ideation-outline" />)}
            {!drag && board?.complex.partitions.map((s, i) => <path key={`p${i}`} d={path([s.a, s.b])} className="ideation-partition" />)}
            {board?.links.map((l) => {
              const a = centre(l.fromId);
              const b = centre(l.toId);
              if (!a || !b) return null;
              const [ax, ay] = S(a);
              const [bx, by] = S(b);
              return (
                <g key={l.id} data-item={l.id} className={`ideation-link kind-${l.kind}${selected === l.id ? ' on' : ''}`}>
                  <line x1={ax} y1={ay} x2={bx} y2={by} className="ideation-link-hit" />
                  <line x1={ax} y1={ay} x2={bx} y2={by} markerEnd={l.directed ? 'url(#ideation-arrow)' : undefined} />
                  {l.label && <text x={(ax + bx) / 2} y={(ay + by) / 2 - 6} data-no-i18n="">{l.label}</text>}
                </g>
              );
            })}
            {board?.notes.map((n) => <Note key={n.id} n={n} f={f} o={offset(n.id)} on={selected === n.id} from={connectFrom === n.id} />)}
            {draft.length > 0 && (
              <g className="ideation-draft">
                <path d={path(hover ? [...draft, hover] : draft)} />
                {draft.map((p, i) => { const [x, y] = S(p); return <circle key={i} cx={x} cy={y} r={3.5} />; })}
              </g>
            )}
            {tool === 'cell' && hover && (() => { const [x, y] = S(hover); return <circle cx={x} cy={y} r={4} className="ideation-hover" />; })()}
          </svg>
          {board && board.cells.length === 0 && board.notes.length === 0 && draft.length === 0 && (
            <p className="ideation-hint muted small">Pick Room and click the corners of a room; rooms that touch share a wall. Notes, decisions and steps go anywhere.</p>
          )}
        </div>
        <aside className="ideation-side">
          <BoardFields board={board} />
          {sel && 'polygon' in sel && <CellFields key={sel.id} cell={sel} />}
          {sel && 'at' in sel && <NoteFields key={sel.id} note={sel} />}
          {sel && 'fromId' in sel && <p className="muted small">A connector: delete it with Delete.</p>}
          {board && board.complex.overlaps.length > 0 && (
            <p className="error-text small">{board.complex.overlaps.map((o) => `${o.aName} / ${o.bName}`).join(', ')}: overlapping rooms, draw them side by side.</p>
          )}
          {board?.log && <LogList entries={log} onClear={() => void clearLog(board.id)} />}
          {board && <button type="button" className="btn ideation-delete" onClick={() => void deleteBoard(board.id)}><Trash2 size={14} />Delete board</button>}
        </aside>
      </div>
    </div>
  );
}

function Grid({ f, w, h, step }: { f: Frame; w: number; h: number; step: number }) {
  const [x0, y1] = toModel(f, 0, 0);
  const [x1, y0] = toModel(f, w, h);
  const lines: JSX.Element[] = [];
  for (let x = Math.ceil(x0 / step) * step; x <= x1 && lines.length < 400; x += step) { const [sx] = toScreen(f, [x, 0]); lines.push(<line key={`x${x}`} x1={sx} y1={0} x2={sx} y2={h} />); }
  for (let y = Math.ceil(y0 / step) * step; y <= y1 && lines.length < 800; y += step) { const [, sy] = toScreen(f, [0, y]); lines.push(<line key={`y${y}`} x1={0} y1={sy} x2={w} y2={sy} />); }
  return <g className="ideation-grid">{lines}</g>;
}

function Note({ n, f, o, on, from }: { n: IdeationNote; f: Frame; o: Pt; on: boolean; from: boolean }) {
  const [x, y] = toScreen(f, [n.at[0] + o[0], n.at[1] + NOTE_H + o[1]]);
  const [w, h] = [NOTE_W * f.scale, NOTE_H * f.scale];
  const kindLabel = n.kind === 'decision' ? 'Decision' : n.kind === 'logicNode' ? 'Step' : 'Note';
  return (
    <g data-item={n.id} className={`ideation-note kind-${n.kind}${on ? ' on' : ''}${from ? ' from' : ''}`}>
      <rect x={x} y={y} width={w} height={h} rx={n.kind === 'logicNode' ? h / 2 : 4} style={{ fill: n.color ?? undefined }} />
      <foreignObject x={x} y={y} width={w} height={h} pointerEvents="none">
        <div className="ideation-note-body">
          <strong>{n.title === kindLabel ? kindLabel : <span data-no-i18n="">{n.title}</span>}</strong>
          <span data-no-i18n="">{n.text}</span>
        </div>
      </foreignObject>
    </g>
  );
}

function BoardFields({ board }: { board: IdeationRead | null }) {
  const storeys = useSession((s) => s.nodes);
  const levels = useMemo(() => [...storeys.values()].filter((n) => n.type === 'IfcBuildingStorey').sort((a, b) => Number(a.props.elevation ?? 0) - Number(b.props.elevation ?? 0)), [storeys]);
  if (!board) return null;
  return (
    <section className="ideation-fields">
      <label>Name<input key={board.id + board.name} defaultValue={board.name} data-no-i18n="" onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== board.name) void updateBoard(board.id, { name: v }); }} /></label>
      <label>Level<select value={board.storeyId ?? ''} onChange={(e) => void updateBoard(board.id, { storeyId: e.target.value || null })}>
        {levels.map((l) => <option key={l.id} value={l.id} data-no-i18n="">{l.name}</option>)}
      </select></label>
      <label className="ideation-check" title="Names and times are kept in the project's file">
        <input type="checkbox" checked={board.log} data-ideation-log onChange={(e) => void setLog(board.id, e.target.checked)} />Keep a log of authors and decisions
      </label>
    </section>
  );
}

function CellFields({ cell }: { cell: IdeationRead['cells'][number] }) {
  const target = typeof cell.roomConfig.target === 'number' ? cell.roomConfig.target : '';
  return (
    <section className="ideation-fields" data-ideation-cell-fields>
      <h4>Room</h4>
      <label>Name<input defaultValue={cell.name} data-no-i18n="" data-ideation-cell-name onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== cell.name) void updateCell(cell.id, { name: v }); }} /></label>
      <label>Function<select data-i18n-ctx="ideation" value={FUNCTIONS.includes(cell.function) ? cell.function : ''} data-ideation-cell-function onChange={(e) => void updateCell(cell.id, { function: e.target.value })}>
        {!FUNCTIONS.includes(cell.function) && <option value="" data-no-i18n="">{cell.function}</option>}
        {FUNCTIONS.map((fn) => <option key={fn} value={fn}>{fn === 'terrace' ? 'Terrace' : fn === 'balcony' ? 'Balcony' : fn === 'loggia' ? 'Loggia' : fn === 'porch' ? 'Porch' : fn}</option>)}
      </select></label>
      <label>Status<select data-i18n-ctx="ideation" value={cell.status} onChange={(e) => void updateCell(cell.id, { status: e.target.value })}>
        {STATUSES.map((s) => <option key={s} value={s}>{s === 'draft' ? 'Draft' : s === 'proposed' ? 'Proposed' : s === 'approved' ? 'Approved' : 'Locked'}</option>)}
      </select></label>
      <label>Target area (m²)<input type="number" min={0} step={0.5} defaultValue={target}
        onBlur={(e) => { const v = Number(e.target.value); const rc = { ...cell.roomConfig }; if (v > 0) rc.target = v; else delete rc.target; void updateCell(cell.id, { roomConfig: rc }); }} /></label>
      <p className="muted small">{`${cell.area.toFixed(2)} m²`}</p>
    </section>
  );
}

function NoteFields({ note }: { note: IdeationNote }) {
  return (
    <section className="ideation-fields">
      <h4>{note.kind === 'decision' ? 'Decision' : note.kind === 'logicNode' ? 'Step' : 'Note'}</h4>
      <label>Title<input defaultValue={note.title} data-no-i18n="" onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== note.title) void updateNote(note.id, { title: v }); }} /></label>
      <label>Text<textarea rows={4} defaultValue={note.text} data-no-i18n="" data-ideation-note-text onBlur={(e) => { if (e.target.value !== note.text) void updateNote(note.id, { text: e.target.value }); }} /></label>
    </section>
  );
}

function LogList({ entries, onClear }: { entries: LogEntry[]; onClear: () => void }) {
  return (
    <section className="ideation-fields ideation-log" data-ideation-log-list>
      <h4>Log</h4>
      {entries.length === 0 && <p className="muted small">Nothing logged yet.</p>}
      <ol>
        {[...entries].reverse().slice(0, 100).map((e) => (
          <li key={e.seq} className="small">
            <span className="muted" data-no-i18n="">{`${new Date(e.at).toLocaleString()} · ${e.author}`}</span>
            <span data-no-i18n="">{e.summary ?? e.action}</span>
            {e.decision && <em data-no-i18n="">{e.decision}</em>}
          </li>
        ))}
      </ol>
      {entries.length > 0 && <button type="button" className="btn" onClick={onClear}>Clear the log</button>}
    </section>
  );
}
