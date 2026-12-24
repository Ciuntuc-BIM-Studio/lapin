/**
 * The ideation board's view (a pane of its own, fetched the first time it opens): rooms sketched as polygons by clicks, sticky
 * notes, decision cards and steps, connectors between them; moved, renamed, deleted; and Build shell, which sends the rooms to
 * the one Shell through the engine. Everything drawn comes from `ideation.read` (areas, the outline, who touches whom): the
 * view keeps only the gesture in progress.
 */

import { useCallback, useEffect, useMemo, useRef, useState, type PointerEvent as ReactPointerEvent } from 'react';
import { ArrowRightLeft, Building2, ClipboardCopy, Columns3, Hand, Layers, Maximize, MousePointer2, Pentagon, Plus, Square, StickyNote, Trash2, Workflow, Gavel } from 'lucide-react';
import { useSession } from '../../engine/session';
import {
  addCell, addLevel, addNote, ALL_LEVELS, buildShell, linkLevel, removeLevel, setLevelShown, updateStorey, clearLog, connect, copyContext, deleteBoard, fit, GRID, moveCorner, moveItems, NOTE_H, NOTE_W, newBoard, openBoard, projectBoards, pushEdge,
  readBoard, readLog, rectCorners, removeCorner, removeItems, setArc, setLog, setSideLength, snapPoint, splitEdge, toModel, toScreen, updateBoard, updateCell, updateNote, useIdeation,
  type Frame, type IdeationLevel, type IdeationNote, type IdeationRead, type LogEntry, type Pt,
} from './store';
import { along, area, moveCorner as previewCorner, outlineOf, outlinePath, partToNearerEnd, sidePath, push as previewPush, setArc as previewArc, ShapeError, side, sideMiddle, squareCorner, type Outline } from './shapes';
import { liveBegin, liveCommit, liveCursor, liveEnd, liveFields, liveLock, livePoint, liveTaken, liveToggleMode, liveTyped, useLive } from '../../viewport/liveInput';
import { LiveBox } from '../../viewport/LiveBox';
import { Marks, type Shown } from '../../viewport/TempDimMarks';
import { openContextMenu } from '../../shell/ContextMenu';
import { usePrefs } from '../../app/prefs';
import { notify } from '../../app/store';
import { t as tr } from '../../i18n';
import './ideation.css';

type Tool = 'select' | 'pan' | 'cell' | 'note' | 'decision' | 'logicNode' | 'connect';
/** How the Room tool draws (decisions 4390–4391): a rectangle by two corners by default, or a polygon by its corners. */
type RoomShape = 'rect' | 'polygon';
/** The live box's owner while the board draws or drags a grip. */
const OWNER = 'ideation';

/** A grip of the selected room being dragged (decisions 4392–4395). `base` is where the live box measures from (metres). */
type Edit =
  | { kind: 'push'; cell: string; side: number; part?: [number, number]; base: Pt; normal: Pt; o: Outline }
  | { kind: 'corner'; cell: string; corner: number; base: Pt; o: Outline }
  | { kind: 'arc'; cell: string; side: number; base: Pt; normal: Pt; o: Outline; was: number };

const v2 = (p: Pt) => ({ x: p[0], y: p[1] });
const pt = (v: { x: number; y: number }): Pt => [v.x, v.y];
const dot = (a: Pt, b: Pt) => a[0] * b[0] + a[1] * b[1];

/** A room's outline as the board reads it. */
const cellOutline = (c: IdeationRead['cells'][number]): Outline => outlineOf(c.polygon, c.arcs);

/** The outline a grip's drag gives at point `p` (metres; the live box's point): what is drawn while it lasts and what it commits. */
function dragResult(e: Edit, p: Pt, free: boolean): { o: Outline; by: number } {
  if (e.kind === 'push') { const by = dot([p[0] - e.base[0], p[1] - e.base[1]], e.normal); return { o: previewPush(e.o, e.side, by, e.part?.[0], e.part?.[1]), by }; }
  if (e.kind === 'arc') { const by = dot([p[0] - e.base[0], p[1] - e.base[1]], e.normal); return { o: previewArc(e.o, e.side, by), by }; }
  return { o: previewCorner(e.o, e.corner, p, free), by: Math.hypot(p[0] - e.base[0], p[1] - e.base[1]) };
}

const FUNCTIONS = ['Living', 'Kitchen', 'Dining', 'Bedroom', 'Bathroom', 'WC', 'Hall', 'Corridor', 'Office', 'Storage', 'Stair', 'terrace', 'balcony', 'loggia', 'porch'];
const LINK_KINDS: [string, string][] = [['adjacency', 'Next to'], ['flow', 'Door between'], ['dependency', 'Depends on'], ['decision', 'Decision']];
const STATUSES = ['draft', 'proposed', 'approved', 'locked'];

export function IdeationView() {
  const nodes = useSession((s) => s.nodes);
  const version = useSession((s) => s.version);
  const boardId = useIdeation((s) => s.boardId);
  const levelPick = useIdeation((s) => s.level);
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
  const [roomShape, setRoomShape] = useState<RoomShape>('rect');
  /** The Room tool's first corner of a rectangle (by a click, or held down for a drag). */
  const [rectFrom, setRectFrom] = useState<{ at: Pt; x: number; y: number } | null>(null);
  const [edit, setEdit] = useState<(Edit & { x: number; y: number; moved: boolean; held: boolean }) | null>(null);
  const [hint, setHint] = useState<string | null>(null);
  const [shift, setShift] = useState(false);
  /** What shows faded under the level drawn on (decision 4412): the level below, another level, or nothing. */
  const [ghostPick, setGhostPick] = useState<string>('below');
  /** The level a room was picked on, in the side-by-side view (its grips drawn there). */
  const [pickedLevel, setPickedLevel] = useState<string | null>(null);
  const live = useLive();
  const dynamicInput = usePrefs((p) => p.dynamicInput);
  /** The last press on a grip, for a double-click on it (split a side, remove a corner). */
  const lastPress = useRef<{ key: string; at: number; x: number; y: number } | null>(null);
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

  // The board's levels (decisions 4410–4419): the one drawn on, or all side by side; a linked level shows its source's rooms.
  const levels: IdeationLevel[] = board?.levels ?? [];
  const primaryLevel = levels.find((l) => l.primary)?.storeyId ?? board?.storeyId ?? null;
  const allMode = levelPick === ALL_LEVELS && levels.length > 1;
  const active = levelPick && levelPick !== ALL_LEVELS && levels.some((l) => l.storeyId === levelPick) ? levelPick : primaryLevel;
  const sourceOf = (sid: string | null): string | null => {
    let at = sid;
    const seen = new Set<string>();
    while (at && !seen.has(at)) { seen.add(at); const next = levels.find((l) => l.storeyId === at)?.sameAs; if (!next) break; at = next; }
    return at;
  };
  const levelOf = (item: { storeyId?: string }): string | null => item.storeyId ?? primaryLevel;
  const cellsOn = (sid: string | null) => board?.cells.filter((c) => levels.length === 0 || levelOf(c) === sourceOf(sid)) ?? [];
  const notesOn = (sid: string | null) => board?.notes.filter((n) => levels.length === 0 || levelOf(n) === sid) ?? [];
  const activeIndex = levels.findIndex((l) => l.storeyId === active);
  const ghostLevel = allMode || !active || ghostPick === 'none' ? null
    : ghostPick === 'below' ? (activeIndex > 0 ? levels[activeIndex - 1]!.storeyId : null)
    : ghostPick !== active && levels.some((l) => l.storeyId === ghostPick) ? ghostPick : null;
  const ghostCells = ghostLevel && sourceOf(ghostLevel) !== sourceOf(active) ? cellsOn(ghostLevel) : [];
  // Corners snap to the rooms of the level drawn on and to those shown under it.
  const corners: Pt[] = [...cellsOn(active), ...ghostCells].flatMap((c) => c.polygon);
  // Side by side: each level's plan beside the one before, as wide as the widest, three metres apart.
  const allPts = board?.cells.flatMap((c) => c.polygon) ?? [];
  const spanX = allPts.length ? Math.max(...allPts.map((p) => p[0])) - Math.min(...allPts.map((p) => p[0])) : 10;
  const topY = allPts.length ? Math.max(...allPts.map((p) => p[1])) : 0;
  const leftX = allPts.length ? Math.min(...allPts.map((p) => p[0])) : 0;
  const stride = spanX + 3;
  const dxOf = (sid: string | null): number => (allMode ? Math.max(0, levels.findIndex((l) => l.storeyId === sid)) * stride : 0);
  const shownLevels: (string | null)[] = allMode ? levels.map((l) => l.storeyId) : [active];
  const fitAll = useCallback(() => {
    const own = allMode ? allPts.flatMap((p) => levels.map((_, i) => [p[0] + i * stride, p[1]] as Pt)) : corners;
    const pts = [...own, ...(board?.notes.flatMap((n) => [n.at, [n.at[0] + NOTE_W, n.at[1] + NOTE_H] as Pt]) ?? [])];
    setFrame(fit(pts, size.w, size.h));
  }, [corners, board, size, allMode, stride]);
  // The first view of a board fits it.
  const fitted = useRef<string | null>(null);
  useEffect(() => { if (board && fitted.current !== board.id && size.w > 0) { fitted.current = board.id; fitAll(); } }, [board, size, fitAll]);

  const f = frame ?? fit([], size.w, size.h);
  const local = (e: { clientX: number; clientY: number }): Pt => {
    const r = box.current!.getBoundingClientRect();
    return toModel(f, e.clientX - r.left, e.clientY - r.top);
  };
  const reach = 12 / f.scale;
  /** The level whose room is picked: where its grips are drawn and measured. */
  const gripLevel = allMode ? pickedLevel ?? active : active;
  /** The pointer in the picked level's own metres (the side-by-side view shifts each level). */
  const localOn = (e: { clientX: number; clientY: number }): Pt => { const p = local(e); return [p[0] - dxOf(gripLevel), p[1]]; };

  const finishCell = useCallback(async () => {
    liveEnd(OWNER);
    if (!id || draft.length < 3) { setDraft([]); return; }
    await addCell(id, draft, undefined, levels.length > 1 ? active : null);
    setDraft([]);
  }, [id, draft]);

  const notifyLevel = () => notify('Pick a level to draw on: side by side, the levels are for looking and reshaping.');
  const cancel = () => { setDraft([]); setConnectFrom(null); setDrag(null); setRectFrom(null); setEdit(null); liveEnd(OWNER); };
  // The live box is the board's while it is open: left to the others when it goes.
  useEffect(() => () => liveEnd(OWNER), []);

  // What a gesture commits, kept in a ref: the live box's commit (Enter after a typed value) calls the latest.
  const act = useRef<{ corner: (p: Pt) => void; rect: (p: Pt) => void; grip: (p: Pt) => void }>({ corner: () => {}, rect: () => {}, grip: () => {} });
  act.current.rect = (p: Pt) => {
    const from = rectFrom?.at ?? (useLive.getState().base ? pt(useLive.getState().base!) : null);
    setRectFrom(null);
    liveEnd(OWNER);
    if (!id || !from || Math.abs(p[0] - from[0]) < 0.01 || Math.abs(p[1] - from[1]) < 0.01) return;
    void addCell(id, rectCorners(from, p), undefined, levels.length > 1 ? active : null);
  };
  act.current.corner = (p: Pt) => {
    const q: Pt = [Math.round(p[0] * 1e4) / 1e4, Math.round(p[1] * 1e4) / 1e4];
    if (draft.length >= 3 && Math.hypot(q[0] - draft[0]![0], q[1] - draft[0]![1]) < 1e-6) { void finishCell(); return; }
    const next = [...draft, q];
    setDraft(next);
    liveBegin(OWNER, v2(q), (v) => act.current.corner(pt(v)));
  };
  act.current.grip = (p: Pt) => {
    const e = edit;
    setEdit(null);
    liveEnd(OWNER);
    if (!e) return;
    let r: { o: Outline; by: number };
    try { r = dragResult(e, p, shift); } catch (err) { if (err instanceof ShapeError) useSession.setState({ error: err.message }); return; }
    if (e.kind === 'push') { if (Math.abs(r.by) > 1e-6) void pushEdge(e.cell, e.side, Math.round(r.by * 1e6) / 1e6, e.part); }
    else if (e.kind === 'arc') { if (Math.abs(r.by - e.was) > 1e-6) void setArc(e.cell, e.side, Math.round(r.by * 1e6) / 1e6); }
    else if (r.by > 1e-6) void moveCorner(e.cell, e.corner, [Math.round(p[0] * 1e6) / 1e6, Math.round(p[1] * 1e6) / 1e6], shift);
  };

  const onKey = (e: React.KeyboardEvent) => {
    e.stopPropagation();
    if ((e.target as HTMLElement).closest('input, textarea, select')) return;
    if (e.key === 'Shift') setShift(true);
    // The live box (dynamic input, as the drafting tools have it): a value typed while drawing or dragging, Tab to the next field, Enter to take it.
    const l = useLive.getState();
    if (l.owner === OWNER && dynamicInput) {
      const typed = liveTyped(l);
      if (/^[0-9.+]$/.test(e.key) || (e.key === '-' && (l[l.focus] || l.mode === 'rect')) || (/^[mcfti]$/i.test(e.key) && /\d/.test(l[l.focus])) || (e.key === '=' && l.lock && !l[l.focus])) {
        e.preventDefault(); useLive.setState({ [l.focus]: l[l.focus] + e.key.toLowerCase() }); return;
      }
      if (e.key === ',' && l.mode === 'rect') { e.preventDefault(); useLive.setState({ focus: 'ang' }); return; }
      if (e.key === ',') { e.preventDefault(); useLive.setState({ [l.focus]: l[l.focus] + '.' }); return; }
      if (e.key === 'Tab') {
        e.preventDefault();
        // A grip dragged with the button down: Tab holds it (it follows the pointer without the button), as Lapin's autohold.
        if (edit && !edit.held) { setEdit({ ...edit, held: true }); return; }
        const fs = liveFields(l); useLive.setState({ focus: fs[(fs.indexOf(l.focus) + 1) % fs.length]! }); return;
      }
      if (e.key === ' ' && l.rect) { e.preventDefault(); liveToggleMode(); return; }
      if (e.key === 'Backspace' && l[l.focus]) { e.preventDefault(); useLive.setState({ [l.focus]: l[l.focus].slice(0, -1) }); return; }
      if (e.key === 'Enter' && typed) { e.preventDefault(); liveCommit(); return; }
      if (e.key === 'Enter' && edit) { e.preventDefault(); act.current.grip(edit.kind === 'corner' && l.cursor ? pt(l.cursor) : pt(livePoint(l) ?? l.cursor ?? v2(edit.base))); return; }
      if (e.key === 'Escape' && typed) { e.preventDefault(); useLive.setState({ len: '', ang: '', rel: '' }); return; }
    }
    if (e.key === 'Escape' && edit) { setEdit(null); liveEnd(OWNER); return; }
    if (e.key === 'Escape') { cancel(); setTool('select'); }
    else if (e.key === 'Enter' && tool === 'cell') void finishCell();
    else if (e.key === 'Backspace' && tool === 'cell' && draft.length > 0) {
      const back = draft.slice(0, -1);
      setDraft(back);
      if (back.length) liveBegin(OWNER, v2(back[back.length - 1]!), (v) => act.current.corner(pt(v))); else liveEnd(OWNER);
    }
    else if ((e.key === 'Delete' || e.key === 'Backspace') && selected) { void removeItems([selected]); setSelected(null); }
    else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z') return;
  };

  const itemAt = (target: EventTarget): string | null => (target as Element).closest('[data-item]')?.getAttribute('data-item') ?? null;

  const cellOf = (cid: string) => board?.cells.find((c) => c.id === cid) ?? null;
  /** The other rooms' corners, for snapping (the selected room's own left out while it is edited). */
  const othersCorners = (except: string | null): Pt[] => [...cellsOn(gripLevel), ...ghostCells].filter((c) => c.id !== except).flatMap((c) => c.polygon);

  /** Where along side i a split at `p` goes: the point taken to the 10 cm grid or to another room's corner, then onto the side. */
  const splitAt = (o: Outline, i: number, p: Pt, cell: string): number => Math.round(along(o, i, snapPoint(p, othersCorners(cell), reach)).t * 1e4) / 1e4;

  /** A grip of the selected room pressed: a side (push, Alt: the part to the nearer corner), a corner, an arc's middle. */
  const startGrip = (e: ReactPointerEvent<SVGSVGElement>, el: Element, p: Pt): boolean => {
    const c = selected ? cellOf(selected) : null;
    if (!c) return false;
    const o = cellOutline(c);
    const sideAt = el.getAttribute('data-side'), cornerAt = el.getAttribute('data-corner'), arcAt = el.getAttribute('data-arc');
    if (sideAt == null && cornerAt == null && arcAt == null) return false;
    const key = `${c.id}:${sideAt ?? ''}:${cornerAt ?? ''}:${arcAt ?? ''}`;
    const now = performance.now();
    const twice = lastPress.current && lastPress.current.key === key && now - lastPress.current.at < 400 && Math.hypot(e.clientX - lastPress.current.x, e.clientY - lastPress.current.y) < 6;
    lastPress.current = { key, at: now, x: e.clientX, y: e.clientY };
    if (twice) {
      // A double-click: a side split where it was clicked, a corner removed (one undo step each).
      lastPress.current = null;
      setEdit(null); liveEnd(OWNER);
      if (sideAt != null) { const i = Number(sideAt); const at = splitAt(o, i, p, c.id); void splitEdge(c.id, i, Math.round(at * 1e4) / 1e4); }
      else if (cornerAt != null) void removeCorner(c.id, Number(cornerAt));
      return true;
    }
    let next: Edit;
    if (cornerAt != null) {
      const k = Number(cornerAt);
      next = { kind: 'corner', cell: c.id, corner: k, base: o.c[k]!, o };
      liveBegin(OWNER, v2(o.c[k]!), (v) => act.current.grip(pt(v)), { delta: true });
    } else if (arcAt != null) {
      const i = Number(arcAt), s0 = side(o, i);
      const mid: Pt = [(s0.a[0] + s0.b[0]) / 2, (s0.a[1] + s0.b[1]) / 2];
      next = { kind: 'arc', cell: c.id, side: i, base: mid, normal: s0.out, o, was: -(o.r[i] ?? 0) };
      liveBegin(OWNER, v2(mid), (v) => act.current.grip(pt(v)));
      liveLock({ from: v2(mid), dir: v2(s0.out) }, true, 'Sagitta, outwards');
    } else {
      const i = Number(sideAt), s0 = side(o, i);
      const part = e.altKey && Math.abs(o.r[i] ?? 0) < 1e-9 ? partToNearerEnd(o, i, splitAt(o, i, p, c.id)) : undefined;
      // The live box measures from the point pressed, on the side: the distance typed is how far the side (or its part) moves.
      const t = Math.min(Math.max(along(o, i, p).t, 0), s0.length);
      const base: Pt = [s0.a[0] + s0.dir[0] * t, s0.a[1] + s0.dir[1] * t];
      next = { kind: 'push', cell: c.id, side: i, part, base, normal: s0.out, o };
      liveBegin(OWNER, v2(base), (v) => act.current.grip(pt(v)));
      liveLock({ from: v2(base), dir: v2(s0.out) }, true, part ? 'Part of the side, along its normal' : 'Side, along its normal');
    }
    liveCursor(v2(next.base));
    setEdit({ ...next, x: e.clientX, y: e.clientY, moved: false, held: false });
    (e.target as Element).setPointerCapture?.(e.pointerId);
    return true;
  };

  /** Where a dragged grip goes for the pointer at `p`: a side's offset on the 10 cm grid or onto another room's corner, a corner snapped as when drawing. */
  const gripCursor = (ed: Edit, p: Pt): Pt => {
    const others = othersCorners(ed.cell);
    if (ed.kind === 'corner') return snapPoint(p, others, reach);
    let by = dot([p[0] - ed.base[0], p[1] - ed.base[1]], ed.normal);
    if (ed.kind === 'push') {
      const c0 = dot(ed.base, ed.normal);
      const axis = Math.abs(Math.abs(ed.normal[0]) - 1) < 1e-9 || Math.abs(Math.abs(ed.normal[1]) - 1) < 1e-9;
      let c = c0 + by;
      c = axis ? Math.round(c / GRID) * GRID : c0 + Math.round(by / GRID) * GRID;
      let best = reach;
      for (const q of others) { const cq = dot(q, ed.normal); if (Math.abs(cq - (c0 + by)) < best) { best = Math.abs(cq - (c0 + by)); c = cq; } }
      by = c - c0;
    } else by = Math.round(by / GRID) * GRID;
    return [ed.base[0] + ed.normal[0] * by, ed.base[1] + ed.normal[1] * by];
  };

  const onDown = (e: ReactPointerEvent<SVGSVGElement>) => {
    // The temporary dimensions' values and dots are their own (Marks): a click there types a value.
    if ((e.target as Element).closest('[data-overlay-hit], foreignObject')) return;
    box.current?.focus();
    const p = local(e);
    // A grip held (Tab while dragging): this click puts it here.
    if (edit?.held && e.button === 0) { const l = useLive.getState(); act.current.grip(liveTyped(l) ? pt(livePoint(l)!) : gripCursor(edit, localOn(e))); return; }
    if (e.button === 0 && tool === 'select') {
      const grip = (e.target as Element).closest('[data-side], [data-corner], [data-arc]');
      if (grip && startGrip(e, grip, localOn(e))) return;
    }
    const item = itemAt(e.target);
    if (e.button === 1 || tool === 'pan' || (tool === 'select' && !item && e.button === 0)) {
      setPan({ x: e.clientX, y: e.clientY, frame: f });
      if (tool === 'select' && !item) setSelected(null);
      (e.target as Element).setPointerCapture?.(e.pointerId);
      return;
    }
    if (e.button !== 0 || !id) return;
    if (allMode && (tool === 'cell' || tool === 'note' || tool === 'decision' || tool === 'logicNode')) { notifyLevel(); return; }
    if (tool === 'cell' && roomShape === 'rect') {
      const q = snapPoint(p, corners, reach);
      const taken = rectFrom ? liveTaken(v2(q), [OWNER]) : null;
      if (rectFrom) { act.current.rect(taken ? pt(taken.point) : q); return; }
      setRectFrom({ at: q, x: e.clientX, y: e.clientY });
      liveBegin(OWNER, v2(q), (v) => act.current.rect(pt(v)), { rect: 'ideation.room' });
      liveCursor(v2(q));
      (e.target as Element).setPointerCapture?.(e.pointerId);
      return;
    }
    if (tool === 'cell') {
      const q = snapPoint(p, [...corners, ...draft], reach);
      const taken = draft.length ? liveTaken(v2(q), [OWNER]) : null;
      if (taken) { act.current.corner(pt(taken.point)); return; }
      if (draft.length >= 3 && Math.hypot(q[0] - draft[0]![0], q[1] - draft[0]![1]) < 1e-6) { void finishCell(); return; }
      if (e.detail >= 2) { void finishCell(); return; }
      act.current.corner(q);
      return;
    }
    if (tool === 'note' || tool === 'decision' || tool === 'logicNode') {
      void addNote(id, snapPoint(p, [], 0), tool, levels.length > 1 ? active : null);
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
      setPickedLevel((e.target as Element).closest('[data-level-layer]')?.getAttribute('data-level-layer') ?? null);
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
    if (e.shiftKey !== shift) setShift(e.shiftKey);
    if (edit) {
      if (!edit.moved && Math.hypot(e.clientX - edit.x, e.clientY - edit.y) > 4) setEdit({ ...edit, moved: true });
      liveCursor(v2(gripCursor(edit, localOn(e))));
      return;
    }
    if (drag) {
      const raw: Pt = [p[0] - drag.from[0], p[1] - drag.from[1]];
      setDrag({ ...drag, by: [Math.round(raw[0] * 10) / 10, Math.round(raw[1] * 10) / 10] });
      return;
    }
    if (tool === 'cell') {
      const q = snapPoint(p, [...corners, ...draft], reach);
      setHover(q);
      if (useLive.getState().owner === OWNER) liveCursor(v2(q));
      return;
    }
    // What a grip under the pointer does, said in the hint.
    const g = (e.target as Element).closest('[data-side], [data-corner], [data-arc]');
    const h = !g ? null : g.hasAttribute('data-corner') ? 'corner' : g.hasAttribute('data-arc') ? 'arc' : 'side';
    if (h !== hint) setHint(h);
  };

  const onUp = (e: ReactPointerEvent<SVGSVGElement>) => {
    if (pan) { setPan(null); return; }
    if (edit && !edit.held) {
      // Let go after a drag: the grip is put where the drag has it (or what was typed). A press that did not move does nothing.
      if (!edit.moved && !liveTyped(useLive.getState())) { setEdit(null); liveEnd(OWNER); return; }
      const l = useLive.getState();
      act.current.grip(pt(livePoint(l) ?? l.cursor ?? v2(edit.base)));
      return;
    }
    if (rectFrom && tool === 'cell' && Math.hypot(e.clientX - rectFrom.x, e.clientY - rectFrom.y) > 6) {
      // A rectangle dragged from corner to corner.
      act.current.rect(snapPoint(local(e), corners, reach));
      return;
    }
    if (drag) {
      const { id: moved, by } = drag;
      setDrag(null);
      if (Math.abs(by[0]) > 1e-9 || Math.abs(by[1]) > 1e-9) void moveItems([moved], by);
    }
  };

  /** A right click on a side of the selected room: make it an arc or straight, split it here, push it by a value. */
  const onMenu = (e: React.MouseEvent) => {
    const g = (e.target as Element).closest('[data-side], [data-arc], [data-corner]');
    const c = selected ? cellOf(selected) : null;
    if (!g || !c) return;
    e.preventDefault();
    const o = cellOutline(c);
    const p = localOn(e);
    if (g.hasAttribute('data-corner')) {
      const k = Number(g.getAttribute('data-corner'));
      openContextMenu(e.clientX, e.clientY, [{ label: 'Remove the corner', onSelect: () => void removeCorner(c.id, k), disabled: o.c.length <= 3 }]);
      return;
    }
    const i = Number(g.getAttribute('data-side') ?? g.getAttribute('data-arc'));
    const s0 = side(o, i);
    const bent = Math.abs(o.r[i] ?? 0) > 1e-9;
    openContextMenu(e.clientX, e.clientY, [
      bent ? { label: 'Make it straight', onSelect: () => void setArc(c.id, i, 0) }
        : { label: 'Make an arc', hint: 'Then drag the grip at its middle to set its bulge', onSelect: () => void setArc(c.id, i, Math.round(Math.min(s0.length / 4, 1) * 10) / 10 || 0.1) },
      { label: 'Split the side here', disabled: bent, onSelect: () => void splitEdge(c.id, i, Math.round(splitAt(o, i, p, c.id) * 1e4) / 1e4) },
    ]);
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
  /** The level (its rooms' source) an item is on, for a connector between levels. */
  const itemLevel = (itemId: string): string | null => {
    const c = board?.cells.find((x) => x.id === itemId);
    if (c) return sourceOf(levelOf(c));
    const n = board?.notes.find((x) => x.id === itemId);
    return n ? levelOf(n) : null;
  };
  /** Where a connector ends on an item: on the level it is drawn on (side by side: its own level's place); null when not shown. */
  const centre = (itemId: string): Pt | null => {
    const c = board?.cells.find((x) => x.id === itemId);
    if (c) {
      if (!allMode && levels.length > 1 && levelOf(c) !== sourceOf(active)) return null;
      const o = offset(c.id);
      return [c.centroid[0] + o[0] + dxOf(levelOf(c)), c.centroid[1] + o[1]];
    }
    const n = board?.notes.find((x) => x.id === itemId);
    if (n) {
      if (!allMode && levels.length > 1 && levelOf(n) !== active) return null;
      const o = offset(n.id);
      return [n.at[0] + NOTE_W / 2 + o[0] + dxOf(levelOf(n)), n.at[1] + NOTE_H / 2 + o[1]];
    }
    return null;
  };
  const S = (p: Pt) => toScreen(f, p);
  const path = (pts: Pt[], o: Pt = [0, 0]) => pts.map((p, i) => { const [x, y] = S([p[0] + o[0], p[1] + o[1]]); return `${i ? 'L' : 'M'}${x.toFixed(1)},${y.toFixed(1)}`; }).join(' ');
  const gridStep = f.scale >= 20 ? 1 : f.scale >= 6 ? 5 : 10;

  // The edited room as the grip has it now (the engine makes it when the grip is let go), or why it cannot be.
  let preview: { o: Outline; error?: string } | null = null;
  if (edit) {
    const at = livePoint(live);
    try { preview = { o: dragResult(edit, at ? pt(at) : edit.base, shift).o }; }
    catch (err) { preview = { o: edit.o, error: err instanceof Error ? err.message : String(err) }; }
  }
  const rectPreview: Pt[] | null = tool === 'cell' && roomShape === 'rect' && rectFrom && live.owner === OWNER ? (() => {
    const at = livePoint(live);
    return at ? rectCorners(rectFrom.at, pt(at)) : null;
  })() : null;
  const selCell = selected && tool === 'select' && !drag ? cellsOn(gripLevel).find((c) => c.id === selected) ?? null : null;
  const selOutline = selCell ? cellOutline(selCell) : null;
  const shownOutline = edit && preview ? preview.o : selOutline;
  const dims: Shown[] = [];
  if (shownOutline && selCell) dims.push(...sideDims(shownOutline, S, selCell.id, !edit));
  if (edit?.kind === 'push' && preview && !preview.error) dims.push(...depthDim(preview.o, edit, S));
  if (rectPreview) dims.push(...sideDims(outlineOf(rectPreview), S, 'draft', false).slice(0, 2));
  if (draft.length > 0 && tool === 'cell') {
    const end = live.owner === OWNER ? livePoint(live) : null;
    const pts = end ? [...draft, pt(end)] : draft;
    for (let i = 0; i + 1 < pts.length; i++) dims.push(segDim(pts[i]!, pts[i + 1]!, S, `d${i}`));
  }
  const hintText = edit?.held ? 'Click to put it here, or type a value and press Enter; Esc leaves it as it was'
    : edit ? 'Type a value and press Enter (in the project\'s unit); Tab holds the grip without the button'
    : hint === 'side' ? 'Drag: push the side · Alt+drag: only the part from the pointer to the nearer corner (an L) · Double-click: split here · Right-click: make an arc'
    : hint === 'corner' ? 'Drag: move the corner (a square corner stays square; Shift: free) · Double-click: remove it'
    : hint === 'arc' ? 'Drag: the arc\'s bulge · Right-click: make it straight'
    : tool === 'cell' && roomShape === 'rect' ? (rectFrom ? 'Click the opposite corner, or type the width and depth (4000,3000) and press Enter' : 'Click or drag from one corner of the room to the opposite one')
    : tool === 'cell' ? 'Click the corners; type a length and press Enter for an exact side; double-click or Enter to close'
    : null;
  const sel = selected ? board?.cells.find((c) => c.id === selected) ?? board?.notes.find((n) => n.id === selected) ?? board?.links.find((l) => l.id === selected) ?? null : null;

  const tools: [Tool, string, JSX.Element][] = [
    ['select', 'Select and move', <MousePointer2 size={15} key="s" />],
    ['pan', 'Pan', <Hand size={15} key="p" />],
    ['cell', roomShape === 'rect' ? 'Room: a rectangle by two opposite corners' : 'Room: click its corners, double-click or Enter to close', roomShape === 'rect' ? <Square size={15} key="c" /> : <Pentagon size={15} key="c" />],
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
        <button type="button" className="icon" title="New ideation board" aria-label="New ideation board" onClick={() => void newBoard().then((b) => { if (b) { fitted.current = null; openBoard(b); } })}><Plus size={15} /></button>
        <LevelBar board={board} active={active} allMode={allMode} ghostPick={ghostPick} setGhostPick={setGhostPick} onLevel={() => { cancel(); fitted.current = null; }} />
        <span className="ideation-sep" />
        {tools.map(([t, label, icon]) => (
          <button key={t} type="button" className={`icon${tool === t ? ' on' : ''}`} title={label} aria-pressed={tool === t} data-ideation-tool={t} disabled={allMode && (t === 'cell' || t === 'note' || t === 'decision' || t === 'logicNode')}
            onClick={() => { cancel(); setTool(t); }}>{icon}</button>
        ))}
        {tool === 'cell' && (
          <select className="mini-select" value={roomShape} aria-label="Room shape" data-ideation-shape onChange={(e) => { cancel(); setRoomShape(e.target.value as RoomShape); }}>
            <option value="rect">Rectangle</option>
            <option value="polygon">Polygon</option>
          </select>
        )}
        {tool === 'connect' && (
          <select className="mini-select" value={linkKind} aria-label="Connector kind" data-ideation-link-kind onChange={(e) => setLinkKind(e.target.value)}>
            {LINK_KINDS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
          </select>
        )}
        <button type="button" className="icon" title="Delete the selected item" aria-label="Delete the selected item" disabled={!selected} onClick={() => { if (selected) void removeItems([selected]); setSelected(null); }}><Trash2 size={15} /></button>
        <button type="button" className="icon" title="Fit the board" aria-label="Fit the board" onClick={fitAll}><Maximize size={15} /></button>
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
        <div className="ideation-canvas" ref={box} tabIndex={0} onKeyDown={onKey} onKeyUp={(e) => { if (e.key === 'Shift') setShift(false); }} onWheel={onWheel}>
          <svg width={size.w} height={size.h} onPointerDown={onDown} onPointerMove={onMove} onPointerUp={onUp} onPointerLeave={() => setHover(null)} onContextMenu={onMenu}
            className={`ideation-svg tool-${tool}`} data-frame={`${f.scale} ${f.ox} ${f.oy}`}>
            <defs>
              <marker id="ideation-arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" className="ideation-arrow" /></marker>
            </defs>
            <Grid f={f} w={size.w} h={size.h} step={gridStep} />
            {shownLevels.map((L) => {
              const src = sourceOf(L);
              const lv = levels.find((x) => x.storeyId === L);
              const here = L === gripLevel;
              return (
                <g key={L ?? 'board'} data-level-layer={L ?? undefined} transform={allMode ? `translate(${(dxOf(L) * f.scale).toFixed(1)} 0)` : undefined}>
                  {allMode && lv && (() => { const [x, y] = S([leftX, topY + 1]); return <text x={x} y={y} className="ideation-level-name" data-no-i18n="">{lv.sameAs ? `${lv.name} = ${levels.find((x) => x.storeyId === lv.sameAs)?.name ?? ''}` : lv.name}{` · ${lv.area.toFixed(1)} m²`}</text>; })()}
                  {ghostCells.map((c) => <path key={`g${c.id}`} d={outlinePath(cellOutline(c), S)} className="ideation-ghost" data-ideation-ghost />)}
                  {cellsOn(L).map((c) => {
                    const o = offset(c.id);
                    const [cx, cy] = S([c.centroid[0] + o[0], c.centroid[1] + o[1]]);
                    const editing = here && edit?.cell === c.id;
                    const shape = editing && preview ? preview.o : cellOutline(c);
                    const shown = editing && preview && !preview.error ? area(preview.o) : c.area;
                    return (
                      <g key={c.id} data-item={c.id} className={`ideation-cell${selected === c.id ? ' on' : ''}${connectFrom === c.id ? ' from' : ''}${editing ? ' editing' : ''}${editing && preview?.error ? ' refused' : ''}${src !== L ? ' linked' : ''}`}>
                        <path d={outlinePath(shape, (p) => S([p[0] + o[0], p[1] + o[1]]))} style={{ fill: c.color ?? undefined }} />
                        <text x={cx} y={cy - 4} className="ideation-cell-name" data-no-i18n="">{c.name}</text>
                        <text x={cx} y={cy + 12} className="ideation-cell-area" data-no-i18n="">{`${shown.toFixed(1)} m²`}</text>
                      </g>
                    );
                  })}
                  {!drag && !edit && board?.complex.outline.filter((g) => !g.storeyId || g.storeyId === src).map((g, i) => <path key={`o${i}`} d={path([g.a, g.b])} className="ideation-outline" />)}
                  {!drag && !edit && board?.complex.partitions.filter((g) => !g.storeyId || g.storeyId === src).map((g, i) => <path key={`p${i}`} d={path([g.a, g.b])} className="ideation-partition" />)}
                  {notesOn(L).map((n) => <Note key={n.id} n={n} f={f} o={offset(n.id)} on={selected === n.id} from={connectFrom === n.id} />)}
                  {here && selCell && shownOutline && <Grips o={shownOutline} S={S} editing={edit} />}
                  {here && <Marks items={dims} live={!edit && !!selCell} />}
                </g>
              );
            })}
            {board?.links.map((l) => {
              const a = centre(l.fromId);
              const b = centre(l.toId);
              if (!a || !b) return null;
              const [ax, ay] = S(a);
              const [bx, by] = S(b);
              return (
                <g key={l.id} data-item={l.id} className={`ideation-link kind-${l.kind}${selected === l.id ? ' on' : ''}${itemLevel(l.fromId) !== itemLevel(l.toId) ? ' across' : ''}`}>
                  <line x1={ax} y1={ay} x2={bx} y2={by} className="ideation-link-hit" />
                  <line x1={ax} y1={ay} x2={bx} y2={by} markerEnd={l.directed ? 'url(#ideation-arrow)' : undefined} />
                  {l.label && <text x={(ax + bx) / 2} y={(ay + by) / 2 - 6} data-no-i18n="">{l.label}</text>}
                </g>
              );
            })}
            {draft.length > 0 && (
              <g className="ideation-draft">
                <path d={path(hover ? [...draft, hover] : draft)} />
                {draft.map((p, i) => { const [x, y] = S(p); return <circle key={i} cx={x} cy={y} r={3.5} />; })}
              </g>
            )}
            {tool === 'cell' && hover && (() => { const [x, y] = S(hover); return <circle cx={x} cy={y} r={4} className="ideation-hover" />; })()}
            {rectPreview && <g className="ideation-draft"><path d={`${path(rectPreview)} Z`} /></g>}
          </svg>
          {live.owner === OWNER && <LiveBox toScreen={(p) => { const [x, y] = S([p.x + dxOf(gripLevel), p.y]); return { x, y }; }} />}
          {edit && preview?.error && <p className="ideation-refused error-text small" data-ideation-refused>{preview.error}</p>}
          {hintText && (!board || board.cells.length > 0 || draft.length > 0 || rectFrom) && <p className="ideation-hint muted small" data-ideation-hint>{hintText}</p>}
          {board && board.cells.length === 0 && board.notes.length === 0 && draft.length === 0 && !rectFrom && (
            <p className="ideation-hint muted small">Pick Room and draw a room from corner to corner; rooms that touch share a wall. Notes, decisions and steps go anywhere.</p>
          )}
        </div>
        <aside className="ideation-side">
          <BoardFields board={board} />
          {board && <LevelFields board={board} active={active} allMode={allMode} />}
          {sel && 'polygon' in sel && <CellFields key={sel.id} cell={sel} />}
          {sel && 'at' in sel && <NoteFields key={sel.id} note={sel} />}
          {sel && 'fromId' in sel && <p className="muted small">A connector: delete it with Delete.</p>}
          {board && board.complex.overlaps.some((o) => allMode || !o.storeyId || o.storeyId === sourceOf(active)) && (
            <p className="error-text small">{board.complex.overlaps.filter((o) => allMode || !o.storeyId || o.storeyId === sourceOf(active)).map((o) => `${o.aName} / ${o.bName}`).join(', ')}: overlapping rooms, draw them side by side.</p>
          )}
          {board?.log && <LogList entries={log} onClear={() => void clearLog(board.id)} />}
          {board && <button type="button" className="btn ideation-delete" onClick={() => void deleteBoard(board.id)}><Trash2 size={14} />Delete board</button>}
        </aside>
      </div>
    </div>
  );
}

/** The selected room's grips (decisions 4392–4395): a band along each side to push it, a dot on each corner, a diamond on an arc's middle. */
function Grips({ o, S, editing }: { o: Outline; S: (p: Pt) => Pt; editing: Edit | null }) {
  return (
    <g className={`ideation-grips${editing ? ' editing' : ''}`}>
      {o.c.map((_, i) => {
        const d = sidePath(o, i, S);
        const on = editing && editing.kind !== 'corner' && editing.side === i;
        return <path key={`s${i}`} d={d} data-side={i} className={`ideation-side-hit${on ? ' on' : ''}`} />;
      })}
      {o.c.map((_, i) => {
        if (Math.abs(o.r[i] ?? 0) < 1e-9) return null;
        const [x, y] = S(sideMiddle(o, i));
        return <rect key={`a${i}`} x={x - 5} y={y - 5} width={10} height={10} transform={`rotate(45 ${x} ${y})`} data-arc={i} className="ideation-arc-grip" />;
      })}
      {o.c.map((c, k) => { const [x, y] = S(c); return <circle key={`c${k}`} cx={x} cy={y} r={5} data-corner={k} className={`ideation-corner-grip${squareCorner(o, k) ? ' square' : ''}`} />; })}
    </g>
  );
}

/** Screen geometry of a dimension along the segment a → b (metres), `out` px towards `n` (metres, a unit normal). */
function along2(S: (p: Pt) => Pt, a: Pt, b: Pt, n: Pt): Shown['pt'] {
  const A = S(a), B = S(b), N0 = S(n.map((v, i) => a[i]! + v) as Pt);
  const nl = Math.hypot(N0[0] - A[0], N0[1] - A[1]) || 1;
  const N = [(N0[0] - A[0]) / nl, (N0[1] - A[1]) / nl];
  return (t, out) => ({ x: A[0] + (B[0] - A[0]) * t + N[0]! * out, y: A[1] + (B[1] - A[1]) * t + N[1]! * out });
}

/** A room's sides as temporary dimensions (decision 4395): a straight side's length (typed: its end moves), an arc's sagitta (typed: its bulge). */
function sideDims(o: Outline, S: (p: Pt) => Pt, cell: string, editable: boolean): Shown[] {
  const out: Shown[] = [];
  o.c.forEach((_, i) => {
    const s0 = side(o, i);
    const r = o.r[i] ?? 0;
    if (Math.abs(r) < 1e-9) {
      out.push({
        key: `${cell}:s${i}`, row: 0, a: 0, b: 1, steps: 1, value: s0.length, pt: along2(S, s0.a, s0.b, s0.out), data: { 'ideation-side': String(i) },
        readOnly: !editable, valueTitle: tr('Click to type the side\'s length: its end moves, the side after it stays square'),
        commit: (v) => setSideLength(cell, i, v),
      });
      return;
    }
    const m: Pt = [(s0.a[0] + s0.b[0]) / 2, (s0.a[1] + s0.b[1]) / 2];
    const top = sideMiddle(o, i);
    out.push({
      key: `${cell}:a${i}`, row: 0, a: 0, b: 1, steps: 1, value: Math.abs(r), pt: along2(S, m, top, s0.dir), data: { 'ideation-arc': String(i) },
      readOnly: !editable, valueTitle: tr('Click to type the arc\'s sagitta: how far it bulges from its chord'),
      commit: (v) => setArc(cell, i, r < 0 ? v : -v),
    });
  });
  return out;
}

/** While a side is pushed: how far it is from the side across from it (the room's depth there). */
function depthDim(o: Outline, e: Extract<Edit, { kind: 'push' }>, S: (p: Pt) => Pt): Shown[] {
  // The side pushed, found again by its normal and the base's place along it; the one across: parallel, facing the other way.
  let moved = -1, across = -1, best = Infinity;
  for (let i = 0; i < o.c.length; i++) {
    const s0 = side(o, i);
    if (Math.abs(o.r[i] ?? 0) > 1e-9) continue;
    if (dot(s0.out, e.normal) > 0.9999 && moved < 0) {
      const t = dot([e.base[0] - s0.a[0], e.base[1] - s0.a[1]], s0.dir);
      if (t > -1e-6 && t < s0.length + 1e-6) moved = i;
    }
  }
  if (moved < 0) return [];
  const sm = side(o, moved);
  const mid: Pt = [(sm.a[0] + sm.b[0]) / 2, (sm.a[1] + sm.b[1]) / 2];
  for (let i = 0; i < o.c.length; i++) {
    const s0 = side(o, i);
    if (Math.abs(o.r[i] ?? 0) > 1e-9 || dot(s0.out, e.normal) > -0.9999) continue;
    const t = dot([mid[0] - s0.a[0], mid[1] - s0.a[1]], s0.dir);
    const d = dot([mid[0] - s0.a[0], mid[1] - s0.a[1]], e.normal);
    if (t > -1e-6 && t < s0.length + 1e-6 && d > 0 && d < best) { best = d; across = i; }
  }
  if (across < 0) return [];
  const to: Pt = [mid[0] - e.normal[0] * best, mid[1] - e.normal[1] * best];
  return [{ key: 'depth', row: 1, a: 0, b: 1, steps: 1, value: best, pt: along2(S, to, mid, sm.dir), data: { 'ideation-depth': '1' }, readOnly: true, commit: async () => {} }];
}

/** A segment of a polygon being drawn, as a temporary dimension. */
function segDim(a: Pt, b: Pt, S: (p: Pt) => Pt, key: string): Shown {
  const l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1;
  const n: Pt = [(b[1] - a[1]) / l, -(b[0] - a[0]) / l];
  return { key, row: 0, a: 0, b: 1, steps: 1, value: Math.hypot(b[0] - a[0], b[1] - a[1]), pt: along2(S, a, b, n), data: {}, readOnly: true, commit: async () => {} };
}

/**
 * The board's levels in its bar (decisions 4410–4413): the level drawn on, or all side by side; a new level (a new storey above,
 * a copy of this one, the same as this one, or a storey of the project not on the board yet); what shows faded under it.
 */
function LevelBar({ board, active, allMode, ghostPick, setGhostPick, onLevel }: { board: IdeationRead | null; active: string | null; allMode: boolean; ghostPick: string; setGhostPick: (v: string) => void; onLevel: () => void }) {
  const nodes = useSession((s) => s.nodes);
  if (!board) return null;
  const levels = board.levels ?? [];
  const storeys = [...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey' && !levels.some((l) => l.storeyId === n.id)).sort((a, b) => Number(a.props.elevation ?? 0) - Number(b.props.elevation ?? 0));
  const top = Math.max(...levels.map((l) => l.elevation), -Infinity);
  const next = storeys.find((n) => Number(n.props.elevation ?? 0) > top + 1e-6);
  const add = async (o: Parameters<typeof addLevel>[1]) => {
    const r = await addLevel(board.id, o);
    if (r?.storeyId) { onLevel(); setLevelShown(r.storeyId); }
  };
  const menu = (e: React.MouseEvent) => {
    const r = (e.currentTarget as HTMLElement).getBoundingClientRect();
    openContextMenu(r.left, r.bottom, [
      // The project's storey just over the board's highest level when it is not on the board yet, else a new storey over the highest.
      next ? { label: 'New level above', onSelect: () => void add({ storeyId: next.id }) } : { label: 'New level above', hint: 'A new storey over the highest, empty', onSelect: () => void add({}) },
      { label: 'Duplicate this level', hint: 'A new storey above with a copy of its rooms, to change on its own', disabled: !active, onSelect: () => void add({ copyFrom: active! }) },
      { label: 'Same as this level', hint: 'A new storey above showing the same rooms: edit either, both change', disabled: !active, onSelect: () => void add({ sameAs: active! }) },
      ...(storeys.length ? [{ label: 'Existing storeys', heading: true, onSelect: () => {} }] : []),
      ...storeys.map((n) => ({ label: n.name, raw: true, onSelect: () => void add({ storeyId: n.id }) })),
    ]);
  };
  return (
    <>
      <span className="ideation-sep" />
      <Layers size={14} className="muted" aria-hidden />
      <select className="mini-select" value={allMode ? ALL_LEVELS : active ?? ''} aria-label="Level" data-ideation-level
        onChange={(e) => { onLevel(); setLevelShown(e.target.value); }}>
        {levels.map((l) => <option key={l.storeyId} value={l.storeyId} data-no-i18n="">{l.sameAs ? `${l.name} (= ${levels.find((x) => x.storeyId === l.sameAs)?.name ?? ''})` : l.name}</option>)}
        {levels.length > 1 && <option value={ALL_LEVELS}>All levels side by side</option>}
      </select>
      <button type="button" className="icon" title="Add a level" aria-label="Add a level" data-ideation-add-level onClick={menu}><Plus size={15} /></button>
      {levels.length > 1 && !allMode && (
        <select className="mini-select" value={ghostPick} aria-label="Shown under it" title="What shows faded under the level you draw on; corners snap to it too" data-ideation-ghost-pick onChange={(e) => setGhostPick(e.target.value)}>
          <option value="below">Level below under it</option>
          <option value="none">Nothing under it</option>
          {levels.filter((l) => l.storeyId !== active).map((l) => <option key={l.storeyId} value={l.storeyId} data-no-i18n="">{`${tr('Under it:')} ${l.name}`}</option>)}
        </select>
      )}
      {levels.length > 1 && <button type="button" className={`icon${allMode ? ' on' : ''}`} title="All levels side by side" aria-label="All levels side by side" data-ideation-all-levels onClick={() => { onLevel(); setLevelShown(allMode ? active : ALL_LEVELS); }}><Columns3 size={15} /></button>}
    </>
  );
}

/** The level drawn on, in the side panel (decisions 4410–4415): its storey's name, elevation and height, its link, the areas. */
function LevelFields({ board, active, allMode }: { board: IdeationRead; active: string | null; allMode: boolean }) {
  const levels = board.levels ?? [];
  const level = levels.find((l) => l.storeyId === active);
  if (!level || (levels.length < 2 && !allMode)) return levels.length === 1 ? null : null;
  const total = levels.reduce((s, l) => s + l.area, 0);
  return (
    <section className="ideation-fields" data-ideation-level-fields>
      <h4>Levels</h4>
      <ul className="ideation-levels">
        {[...levels].reverse().map((l) => (
          <li key={l.storeyId} className={l.storeyId === active ? 'on' : undefined}>
            <button type="button" className="link" onClick={() => setLevelShown(l.storeyId)} data-no-i18n="">{l.name}</button>
            <span className="muted small" data-no-i18n="">{`${l.area.toFixed(1)} m²`}</span>
          </li>
        ))}
        <li><strong>Total</strong><span className="small" data-no-i18n="">{`${total.toFixed(1)} m²`}</span></li>
      </ul>
      {!allMode && <>
        <label>Name<input key={level.storeyId + level.name} defaultValue={level.name} data-no-i18n="" onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== level.name) void updateStorey(level.storeyId, { name: v }); }} /></label>
        <label>Elevation (m)<input type="number" step={0.05} key={`e${level.storeyId}${level.elevation}`} defaultValue={level.elevation} onBlur={(e) => { const v = Number(e.target.value); if (Number.isFinite(v) && Math.abs(v - level.elevation) > 1e-9) void updateStorey(level.storeyId, { elevation: v }); }} /></label>
        <label>Height (m)<input type="number" step={0.05} min={1} key={`h${level.storeyId}${level.height}`} defaultValue={level.height} onBlur={(e) => { const v = Number(e.target.value); if (v > 0 && Math.abs(v - level.height) > 1e-9) void updateStorey(level.storeyId, { height: v }); }} /></label>
        <label>Same as<select value={level.sameAs ?? ''} data-ideation-same-as onChange={(e) => void linkLevel(board.id, level.storeyId, e.target.value || null)}>
          <option value="">Its own rooms</option>
          {levels.filter((l) => l.storeyId !== level.storeyId).map((l) => <option key={l.storeyId} value={l.storeyId} data-no-i18n="">{l.name}</option>)}
        </select></label>
        {level.sameAs && <button type="button" className="btn" data-ideation-independent title="Copy the rooms it shows onto it, to change on their own" onClick={() => void linkLevel(board.id, level.storeyId, null)}>Make independent</button>}
        <button type="button" className="btn" data-ideation-remove-level disabled={levels.length < 2} title="Take the level off the board with its rooms and notes; the storey stays in the project"
          onClick={() => void removeLevel(board.id, level.storeyId).then(() => setLevelShown(null))}><Trash2 size={14} />Remove level</button>
      </>}
    </section>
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
