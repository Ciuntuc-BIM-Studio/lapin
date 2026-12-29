/**
 * The ideation board's state in the interface: which board is open, and the commands it sends. The board itself is the
 * engine's (the `ideation` module's LapinIdeation and its cells, notes and connectors): every finished gesture is one
 * engine command, so Ctrl+Z undoes it like any step, and what the canvas shows (areas, who touches whom, the outline) is
 * read back from `ideation.read`, never worked out here.
 */

import { create } from 'zustand';
import { activeStorey, execute, query, useSession } from '../../engine/session';
import { focusPane, notify, useUi } from '../../app/store';

export const IDEATION_CLASS = 'LapinIdeation';
export const VIEW_KIND = 'ideation';

export type Pt = [number, number];

export interface IdeationCell { id: string; name: string; key: string | null; function: string; status: string; storeyId?: string; color: string | null; polygon: Pt[]; arcs?: number[]; area: number; centroid: Pt; roomConfig: Record<string, unknown> }
export interface IdeationNote { id: string; title: string; kind: 'note' | 'decision' | 'logicNode'; text: string; status: string; storeyId?: string; color: string | null; at: Pt }
export interface IdeationLink { id: string; fromId: string; toId: string; kind: string; label: string; directed: boolean }
export interface Segment { a: Pt; b: Pt; length: number; cells: string[]; arc?: boolean; storeyId?: string }
/** A level of the board (decisions 4410–4419): a storey of the project; `sameAs` the level whose rooms it shows (a typical floor). */
export interface IdeationLevel { storeyId: string; name: string; elevation: number; height: number; sameAs: string | null; primary: boolean; cells: number; area: number }
export interface IdeationRead {
  id: string; name: string; storeyId: string | null; log: boolean; shellId: string | null; levels?: IdeationLevel[];
  cells: IdeationCell[]; notes: IdeationNote[]; links: IdeationLink[];
  complex: { cellCount: number; totalArea: number; outline: Segment[]; partitions: Segment[]; adjacencies: { a: string; b: string; aName: string; bName: string; sharedLength: number }[]; overlaps: { a: string; b: string; aName: string; bName: string; area: number; storeyId?: string }[] };
}
export interface LogEntry { seq: number; at: string; author: string; action: string; itemId?: string; itemName?: string; decision?: string; summary?: string }

interface IdeationState {
  boardId: string | null;
  /** The level drawn on (a storey's id), or "all": every level side by side; null: the board's own. */
  level: string | null;
}

export const useIdeation = create<IdeationState>(() => ({ boardId: null, level: null }));
export const ALL_LEVELS = 'all';
export const setLevelShown = (level: string | null): void => useIdeation.setState({ level });

/** The project's boards, by name. */
export function projectBoards(nodes: Map<string, { id: string; type: string; name: string }>): { id: string; name: string }[] {
  return [...nodes.values()].filter((n) => n.type === IDEATION_CLASS).map((n) => ({ id: n.id, name: n.name })).sort((a, b) => a.name.localeCompare(b.name));
}

/** The board shown in the view: the one asked, else the first, else none. */
export function openBoard(id: string | null): void { useIdeation.setState({ boardId: id, level: null }); }

/** The view opened beside the model (as the Graphs panel is), on a board: the one given, the open one, the first, or a new one. */
export async function openPanel(id?: string | null): Promise<void> {
  const nodes = useSession.getState().nodes;
  let board: string | null = id ?? useIdeation.getState().boardId ?? projectBoards(nodes)[0]?.id ?? null;
  if (board && !nodes.has(board)) board = projectBoards(nodes)[0]?.id ?? null;
  if (!board) board = await newBoard();
  openBoard(board);
  const s = useUi.getState();
  const at = s.panes.findIndex((p) => p.view === VIEW_KIND);
  if (at >= 0) { focusPane(at); return; }
  if (s.panes.length < 2) {
    const first = s.panes[0]!;
    useUi.setState({ panes: [first, { ...first, view: VIEW_KIND }], split: 'row', pane: 1, view: VIEW_KIND });
    return;
  }
  focusPane(1);
  useUi.setState({ view: VIEW_KIND });
}

/** A new board on the active storey: its id. */
export async function newBoard(name?: string): Promise<string | null> {
  const storey = activeStorey();
  const r = (await execute('ideation.create', { ...(name ? { name } : {}), ...(storey ? { storeyId: storey.id } : {}) })) as { id?: string } | null;
  return r?.id ?? null;
}

export const readBoard = (id: string): Promise<IdeationRead | null> => query<IdeationRead>('ideation.read', { id });
export const readLog = (id: string): Promise<{ log: boolean; entries: LogEntry[] } | null> => query('ideation.log', { id });

export const addCell = (ideationId: string, polygon: Pt[], name?: string, storeyId?: string | null): Promise<unknown> =>
  execute('ideation.addCell', { ideationId, polygon, ...(name ? { name } : {}), ...(storeyId ? { storeyId } : {}) });
/** A rectangle's corners from two opposite corners, anticlockwise. */
export function rectCorners(a: Pt, b: Pt): Pt[] {
  const [x1, x2] = [Math.min(a[0], b[0]), Math.max(a[0], b[0])];
  const [y1, y2] = [Math.min(a[1], b[1]), Math.max(a[1], b[1])];
  return [[x1, y1], [x2, y1], [x2, y2], [x1, y2]];
}

// A room's outline edited (decisions 4390–4399): the engine's commands, one undo step each (shapes.ts shows them while dragging).
export const pushEdge = (id: string, edge: number, by: number, part?: [number, number]): Promise<unknown> =>
  execute('ideation.pushEdge', { id, edge, by, ...(part ? { from: part[0], to: part[1] } : {}) });
export const splitEdge = (id: string, edge: number, at: number): Promise<unknown> => execute('ideation.splitEdge', { id, edge, at });
export const moveCorner = (id: string, corner: number, to: Pt, free: boolean): Promise<unknown> => execute('ideation.moveCorner', { id, corner, to, free });
export const setArc = (id: string, edge: number, sagitta: number): Promise<unknown> => execute('ideation.setArc', { id, edge, sagitta });
export const removeCorner = (id: string, corner: number): Promise<unknown> => execute('ideation.removeCorner', { id, corner });
export const setSideLength = (id: string, edge: number, length: number): Promise<unknown> => execute('ideation.setSideLength', { id, edge, length });

export const addNote = (ideationId: string, at: Pt, kind: IdeationNote['kind'], storeyId?: string | null): Promise<unknown> =>
  execute('ideation.addNote', { ideationId, at, kind, ...(storeyId ? { storeyId } : {}) });

// The board's levels (decisions 4410–4419), one undo step each; a level's name, elevation and height are its storey's (storey.update).
export const addLevel = (id: string, o: { storeyId?: string; name?: string; height?: number; sameAs?: string; copyFrom?: string }): Promise<{ storeyId?: string } | null> =>
  execute('ideation.addLevel', { id, ...o }) as Promise<{ storeyId?: string } | null>;
export const linkLevel = (id: string, storeyId: string, sameAs: string | null): Promise<unknown> => execute('ideation.setLevel', { id, storeyId, sameAs });
export const removeLevel = (id: string, storeyId: string): Promise<unknown> => execute('ideation.removeLevel', { id, storeyId });
export const updateStorey = (id: string, change: { name?: string; elevation?: number; height?: number }): Promise<unknown> => execute('storey.update', { id, ...change });
export const connect = (fromId: string, toId: string, kind: string): Promise<unknown> => execute('ideation.connect', { fromId, toId, kind });
export const moveItems = (ids: string[], by: Pt): Promise<unknown> => execute('ideation.move', { ids, by });
export const removeItems = (ids: string[]): Promise<unknown> => execute('ideation.removeItem', { ids });
export const updateCell = (id: string, change: Record<string, unknown>): Promise<unknown> => execute('ideation.updateCell', { id, ...change });
export const updateNote = (id: string, change: Record<string, unknown>): Promise<unknown> => execute('ideation.updateNote', { id, ...change });
export const updateBoard = (id: string, change: Record<string, unknown>): Promise<unknown> => execute('ideation.update', { id, ...change });
export const setLog = (id: string, on: boolean): Promise<unknown> => execute('ideation.setLog', { id, on });
export const clearLog = (id: string): Promise<unknown> => execute('ideation.clearLog', { id });

export async function deleteBoard(id: string): Promise<void> {
  await execute('ideation.delete', { id });
  if (useIdeation.getState().boardId === id) openBoard(projectBoards(useSession.getState().nodes)[0]?.id ?? null);
}

/** Build shell: the engine's command, one undo step; then the plan of the board's storey in the model's pane. */
export async function buildShell(id: string, storeyId: string | null): Promise<boolean> {
  const r = (await execute('ideation.buildShell', { id })) as { shellId?: string; made?: boolean; warnings?: string[] } | null;
  if (!r?.shellId) return false;
  const s = useUi.getState();
  const model = s.panes.findIndex((p) => p.view !== VIEW_KIND);
  if (model >= 0) {
    focusPane(model);
    useUi.setState({ view: 'plan', planViewId: null, ...(storeyId ? { storeyId } : {}) });
  }
  // A whole phrase each, so the translator knows it; the engine's warnings (a courtyard filled) said instead when there are any.
  notify(r.warnings?.length ? r.warnings.join(' ') : r.made ? 'Shell built from the board: double-click the house to edit it in the Shell.' : 'Shell updated from the board: double-click the house to edit it in the Shell.');
  return true;
}

/** The board summed up for an assistant (the engine's Markdown), copied to the clipboard. */
export async function copyContext(id: string): Promise<void> {
  const r = await query<{ markdown: string }>('ideation.context', { id });
  if (!r) return;
  try { await navigator.clipboard.writeText(r.markdown); notify('The board\'s summary is copied: paste it to an assistant.'); }
  catch { notify('The clipboard could not be written.'); }
}

// ─── The canvas's own arithmetic (the screen only: what the model holds comes from the engine) ───

/** The grid a corner snaps to (m). */
export const GRID = 0.1;

/** A point taken to the 10 cm grid, or onto a corner nearer than `reach` (m): cells drawn by hand then touch exactly. */
export function snapPoint(p: Pt, corners: readonly Pt[], reach: number): Pt {
  let best: Pt | null = null;
  let d = reach;
  for (const c of corners) {
    const dist = Math.hypot(c[0] - p[0], c[1] - p[1]);
    if (dist <= d) { d = dist; best = c; }
  }
  if (best) return [best[0], best[1]];
  return [Math.round(p[0] / GRID) * GRID, Math.round(p[1] / GRID) * GRID].map((v) => Math.round(v * 1000) / 1000) as Pt;
}

/** The view's frame: metres to the screen, y up. */
export interface Frame { scale: number; ox: number; oy: number }
export const toScreen = (f: Frame, p: Pt): Pt => [f.ox + p[0] * f.scale, f.oy - p[1] * f.scale];
export const toModel = (f: Frame, x: number, y: number): Pt => [(x - f.ox) / f.scale, (f.oy - y) / f.scale];

/** A frame that shows every point given in a box of `w` × `h` pixels, with a margin; 40 px a metre round the origin when there is none. */
export function fit(points: readonly Pt[], w: number, h: number): Frame {
  if (points.length === 0 || w <= 0 || h <= 0) return { scale: 40, ox: 60, oy: Math.max(h - 60, 200) };
  const xs = points.map((p) => p[0]);
  const ys = points.map((p) => p[1]);
  const [x1, x2, y1, y2] = [Math.min(...xs), Math.max(...xs), Math.min(...ys), Math.max(...ys)];
  const scale = Math.max(4, Math.min(200, Math.min((w - 120) / Math.max(x2 - x1, 1), (h - 120) / Math.max(y2 - y1, 1))));
  return { scale, ox: w / 2 - ((x1 + x2) / 2) * scale, oy: h / 2 + ((y1 + y2) / 2) * scale };
}

/** A note's size on the board (m). */
export const NOTE_W = 2.4;
export const NOTE_H = 1.5;
