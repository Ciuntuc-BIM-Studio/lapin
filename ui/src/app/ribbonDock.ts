/**
 * Where the ribbon stands and the floating toolbar (forum: the ribbon docked on the left, topic 354's floating toolbar;
 * decision 1470). Both are kept per workspace, in the browser's storage beside the interface settings: the ribbon at the top
 * (the default), or as a vertical strip of tab icons at the left or right whose groups open as flyouts; and a small movable
 * toolbar over the view holding the tools the user put there (right-click a ribbon tool → Add to floating toolbar, or drag it
 * on). Off by default: a workspace nobody set has the top ribbon and no bar. Works with every mode (Flow, Comfortable…).
 */

import { create } from 'zustand';

export type RibbonPlace = 'top' | 'left' | 'right';
export const RIBBON_PLACES: readonly RibbonPlace[] = ['top', 'left', 'right'];

export interface FloatingBar {
  /** Tool ids in order. */
  tools: string[];
  /** The bar's top-left corner in the window, px. */
  x: number;
  y: number;
  collapsed: boolean;
}

export interface RibbonDockState {
  place: Record<string, RibbonPlace>;
  bars: Record<string, FloatingBar>;
}

const KEY = 'lapin.ribbonDock';
export const EMPTY_BAR: FloatingBar = { tools: [], x: 280, y: 120, collapsed: false };

/** The state from what was kept; anything unreadable is left out. */
export function readDock(raw: unknown): RibbonDockState {
  const out: RibbonDockState = { place: {}, bars: {} };
  const o = raw as { place?: Record<string, unknown>; bars?: Record<string, Partial<FloatingBar>> } | null;
  if (!o || typeof o !== 'object') return out;
  for (const [w, p] of Object.entries(o.place ?? {})) if (RIBBON_PLACES.includes(p as RibbonPlace) && p !== 'top') out.place[w] = p as RibbonPlace;
  for (const [w, b] of Object.entries(o.bars ?? {})) {
    if (!b || typeof b !== 'object') continue;
    const tools = Array.isArray(b.tools) ? b.tools.filter((t): t is string => typeof t === 'string').filter((t, i, a) => a.indexOf(t) === i) : [];
    out.bars[w] = { tools, x: Number.isFinite(b.x) ? b.x! : EMPTY_BAR.x, y: Number.isFinite(b.y) ? b.y! : EMPTY_BAR.y, collapsed: b.collapsed === true };
  }
  return out;
}

function stored(): unknown {
  try { const r = localStorage.getItem(KEY); return r ? JSON.parse(r) : null; } catch { return null; }
}

export const useRibbonDock = create<RibbonDockState>(() => readDock(stored()));

function commit(next: RibbonDockState): void {
  useRibbonDock.setState(next, true);
  try { localStorage.setItem(KEY, JSON.stringify(next)); } catch { /* kept for this session */ }
}

export const placeOf = (s: RibbonDockState, workspace: string): RibbonPlace => s.place[workspace] ?? 'top';
export const barOf = (s: RibbonDockState, workspace: string): FloatingBar | null => s.bars[workspace] ?? null;

export function withPlace(s: RibbonDockState, workspace: string, place: RibbonPlace): RibbonDockState {
  const p = { ...s.place };
  if (place === 'top') delete p[workspace]; else p[workspace] = place;
  return { ...s, place: p };
}

export function withBar(s: RibbonDockState, workspace: string, f: (b: FloatingBar) => FloatingBar): RibbonDockState {
  return { ...s, bars: { ...s.bars, [workspace]: f(s.bars[workspace] ?? EMPTY_BAR) } };
}

/** A tool added at the end (or at `at`), once; an added tool opens a collapsed bar. */
export const withBarTool = (b: FloatingBar, tool: string, at?: number): FloatingBar => {
  const rest = b.tools.filter((t) => t !== tool);
  const i = at === undefined ? rest.length : Math.max(0, Math.min(at, rest.length));
  return { ...b, tools: [...rest.slice(0, i), tool, ...rest.slice(i)], collapsed: false };
};

export const withoutBarTool = (b: FloatingBar, tool: string): FloatingBar => ({ ...b, tools: b.tools.filter((t) => t !== tool) });

/** The bar's corner kept inside a window, with room for its header. */
export function clampBar(x: number, y: number, win: { w: number; h: number }): { x: number; y: number } {
  return { x: Math.max(0, Math.min(x, win.w - 60)), y: Math.max(0, Math.min(y, win.h - 40)) };
}

export const setRibbonPlace = (workspace: string, place: RibbonPlace) => commit(withPlace(useRibbonDock.getState(), workspace, place));
export const changeBar = (workspace: string, f: (b: FloatingBar) => FloatingBar) => commit(withBar(useRibbonDock.getState(), workspace, f));
export const addToFloatingBar = (workspace: string, tool: string, at?: number) => changeBar(workspace, (b) => withBarTool(b, tool, at));
export const removeFromFloatingBar = (workspace: string, tool: string) => changeBar(workspace, (b) => withoutBarTool(b, tool));
export const clearFloatingBar = (workspace: string) => { const bars = { ...useRibbonDock.getState().bars }; delete bars[workspace]; commit({ ...useRibbonDock.getState(), bars }); };
