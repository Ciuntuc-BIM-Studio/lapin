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

/** A divider in a bar's list: a line between tools, or (with a name) a heading that names the group after it (forum topic 454). */
export const DIVIDER = '-';
export const namedDivider = (name: string): string => (name.trim() ? `-:${name.trim()}` : DIVIDER);
export const isDivider = (item: string): boolean => item === DIVIDER || item.startsWith('-:');
export const dividerLabel = (item: string): string => (item.startsWith('-:') ? item.slice(2) : '');

/** A tab of the bar beside the first one: its own list of tools and dividers. */
export interface BarTab { name: string; tools: string[] }

export interface FloatingBar {
  /** Tool ids in order, with dividers (`-`, `-:Name`): the first tab's. */
  tools: string[];
  /** The first tab's name (none: Tools). */
  mainName?: string;
  /** The other tabs, shown at the bar's side once there is one (forum topic 454). */
  tabs?: BarTab[];
  /** The tab in front: 0 the first, 1 the first of `tabs`… (none: the first). */
  tab?: number;
  /** The bar's top-left corner in the window, px. */
  x: number;
  y: number;
  collapsed: boolean;
  /** Closed with its x (forum topic 661): hidden, its tools and tabs kept, and the suggestions too; opened again from Interface settings or by adding a tool. */
  closed?: boolean;
}

/** Which edge of the window the general tools' (Modify) rail stands at: the right, as it always did, or the left, beside the quick tools' rail (forum chat, Akani). */
export type RailPlace = 'right' | 'left';
export const RAIL_PLACES: readonly RailPlace[] = ['right', 'left'];

export interface RibbonDockState {
  place: Record<string, RibbonPlace>;
  /** A workspace's general tools rail at the left; none: at the right. */
  railPlace?: Record<string, 'left'>;
  bars: Record<string, FloatingBar>;
}

const KEY = 'lapin.ribbonDock';
export const EMPTY_BAR: FloatingBar = { tools: [], x: 280, y: 120, collapsed: false };

/** A list of tools and dividers as kept: text only, a tool once (dividers as often as wanted). */
const cleanItems = (raw: unknown): string[] => (Array.isArray(raw) ? raw.filter((t): t is string => typeof t === 'string' && t.length > 0).filter((t, i, a) => isDivider(t) || a.indexOf(t) === i) : []);

/** The state from what was kept; anything unreadable is left out. */
export function readDock(raw: unknown): RibbonDockState {
  const out: RibbonDockState = { place: {}, railPlace: {}, bars: {} };
  const o = raw as { place?: Record<string, unknown>; railPlace?: Record<string, unknown>; bars?: Record<string, Partial<FloatingBar>> } | null;
  if (!o || typeof o !== 'object') return out;
  for (const [w, p] of Object.entries(o.place ?? {})) if (RIBBON_PLACES.includes(p as RibbonPlace) && p !== 'top') out.place[w] = p as RibbonPlace;
  for (const [w, p] of Object.entries(o.railPlace ?? {})) if (p === 'left') out.railPlace![w] = 'left';
  for (const [w, b] of Object.entries(o.bars ?? {})) {
    if (!b || typeof b !== 'object') continue;
    const tools = cleanItems(b.tools);
    const tabs: BarTab[] = [];
    for (const t of Array.isArray(b.tabs) ? b.tabs : []) if (t && typeof t === 'object') tabs.push({ name: typeof t.name === 'string' && t.name.trim() ? t.name.trim() : `Tab ${tabs.length + 2}`, tools: cleanItems(t.tools) });
    out.bars[w] = {
      tools, x: Number.isFinite(b.x) ? b.x! : EMPTY_BAR.x, y: Number.isFinite(b.y) ? b.y! : EMPTY_BAR.y, collapsed: b.collapsed === true,
      ...(b.closed === true ? { closed: true } : {}),
      ...(typeof b.mainName === 'string' && b.mainName.trim() ? { mainName: b.mainName.trim() } : {}),
      ...(tabs.length ? { tabs } : {}),
      ...(tabs.length && Number.isInteger(b.tab) && b.tab! >= 1 && b.tab! <= tabs.length ? { tab: b.tab } : {}),
    };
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
/** Where a workspace's general tools rail stands (default: the right edge). */
export const railPlaceOf = (s: RibbonDockState, workspace: string): RailPlace => s.railPlace?.[workspace] ?? 'right';
export function withRailPlace(s: RibbonDockState, workspace: string, place: RailPlace): RibbonDockState {
  const p = { ...s.railPlace };
  if (place === 'right') delete p[workspace]; else p[workspace] = 'left';
  return { ...s, railPlace: p };
}
export const barOf = (s: RibbonDockState, workspace: string): FloatingBar | null => s.bars[workspace] ?? null;

export function withPlace(s: RibbonDockState, workspace: string, place: RibbonPlace): RibbonDockState {
  const p = { ...s.place };
  if (place === 'top') delete p[workspace]; else p[workspace] = place;
  return { ...s, place: p };
}

export function withBar(s: RibbonDockState, workspace: string, f: (b: FloatingBar) => FloatingBar): RibbonDockState {
  return { ...s, bars: { ...s.bars, [workspace]: f(s.bars[workspace] ?? EMPTY_BAR) } };
}

/** The tab in front (0: the first). */
export const activeTab = (b: FloatingBar): number => (b.tab != null && b.tab >= 1 && b.tab <= (b.tabs?.length ?? 0) ? b.tab : 0);
/** Every tool the bar holds, on any tab (dividers left out), once. */
export const allBarTools = (b: FloatingBar): string[] => [...new Set([...b.tools, ...(b.tabs ?? []).flatMap((t) => t.tools)].filter((t) => !isDivider(t)))];
/** The tools and dividers of the tab in front. */
export const activeItems = (b: FloatingBar): string[] => { const t = activeTab(b); return t === 0 ? b.tools : b.tabs![t - 1].tools; };
export const tabName = (b: FloatingBar, i: number): string => (i === 0 ? b.mainName ?? 'Tools' : b.tabs?.[i - 1]?.name ?? '');
/** Whether any tab holds the tool. */
export const barHasTool = (b: FloatingBar, tool: string): boolean => b.tools.includes(tool) || !!b.tabs?.some((t) => t.tools.includes(tool));
/** The tab in front with its list made by `f`. */
const withItems = (b: FloatingBar, f: (items: string[]) => string[]): FloatingBar => {
  const t = activeTab(b);
  return t === 0 ? { ...b, tools: f(b.tools) } : { ...b, tabs: b.tabs!.map((x, i) => (i === t - 1 ? { ...x, tools: f(x.tools) } : x)) };
};
const insertAt = (items: string[], item: string, at?: number): string[] => {
  const i = at === undefined ? items.length : Math.max(0, Math.min(at, items.length));
  return [...items.slice(0, i), item, ...items.slice(i)];
};

/** A tool added at the end (or at `at`) of the tab in front, once on a tab; an added tool opens a collapsed bar. */
export const withBarTool = (b: FloatingBar, tool: string, at?: number): FloatingBar => {
  const { closed: _was, ...rest } = withItems(b, (items) => insertAt(items.filter((t) => t !== tool), tool, at));
  return { ...rest, collapsed: false };
};

/** The bar closed, or shown again (forum topic 661): its tools are kept either way. */
export const withClosed = (b: FloatingBar, closed: boolean): FloatingBar => {
  const { closed: _was, ...rest } = b;
  return closed ? { ...rest, closed: true } : rest;
};

/** A divider (named: a heading for the group after it) at `at`, the end by default, of the tab in front. */
export const withDivider = (b: FloatingBar, at?: number, name = ''): FloatingBar => withItems(b, (items) => insertAt(items, namedDivider(name), at));

/** A tool taken out of the tab in front. */
export const withoutBarTool = (b: FloatingBar, tool: string): FloatingBar => withItems(b, (items) => items.filter((t) => t !== tool));

/** The item at a place of the tab in front taken out (how a divider goes). */
export const withoutBarItemAt = (b: FloatingBar, i: number): FloatingBar => withItems(b, (items) => items.filter((_, k) => k !== i));

/** The divider at a place of the tab in front given another name (empty: a plain line). */
export const withDividerName = (b: FloatingBar, i: number, name: string): FloatingBar => withItems(b, (items) => items.map((t, k) => (k === i && isDivider(t) ? namedDivider(name) : t)));

/** A new, empty tab, in front. */
export const withNewTab = (b: FloatingBar, name: string): FloatingBar => {
  const tabs = [...(b.tabs ?? []), { name: name.trim() || `Tab ${(b.tabs?.length ?? 0) + 2}`, tools: [] }];
  return { ...b, tabs, tab: tabs.length, collapsed: false };
};

export const withActiveTab = (b: FloatingBar, i: number): FloatingBar => {
  const { tab: _was, ...rest } = b;
  return i >= 1 && i <= (b.tabs?.length ?? 0) ? { ...rest, tab: i } : rest;
};

export const withTabName = (b: FloatingBar, i: number, name: string): FloatingBar => {
  const n = name.trim();
  if (i === 0) { const { mainName: _was, ...rest } = b; return n ? { ...rest, mainName: n } : rest; }
  return n && b.tabs?.[i - 1] ? { ...b, tabs: b.tabs.map((t, k) => (k === i - 1 ? { ...t, name: n } : t)) } : b;
};

/** A tab removed; taking the first away makes the next the first. The last tab cannot go: remove the bar instead. */
export const withoutTab = (b: FloatingBar, i: number): FloatingBar => {
  const tabs = b.tabs ?? [];
  if (!tabs.length) return b;
  const { tab: _was, ...rest } = b;
  if (i === 0) { const [first, ...others] = tabs; const { mainName: _n, tabs: _all, ...bare } = rest; return { ...bare, tools: first.tools, ...(first.name ? { mainName: first.name } : {}), ...(others.length ? { tabs: others } : {}) }; }
  const others = tabs.filter((_, k) => k !== i - 1);
  const { tabs: _t, ...bare } = rest;
  return { ...bare, ...(others.length ? { tabs: others } : {}) };
};

/** The bar's corner kept inside a window, with room for its header. */
export function clampBar(x: number, y: number, win: { w: number; h: number }): { x: number; y: number } {
  return { x: Math.max(0, Math.min(x, win.w - 60)), y: Math.max(0, Math.min(y, win.h - 40)) };
}

export const setRailPlace = (workspace: string, place: RailPlace) => commit(withRailPlace(useRibbonDock.getState(), workspace, place));
export const setRibbonPlace = (workspace: string, place: RibbonPlace) => commit(withPlace(useRibbonDock.getState(), workspace, place));
export const changeBar = (workspace: string, f: (b: FloatingBar) => FloatingBar) => commit(withBar(useRibbonDock.getState(), workspace, f));
export const addToFloatingBar = (workspace: string, tool: string, at?: number) => changeBar(workspace, (b) => withBarTool(b, tool, at));
export const removeFromFloatingBar = (workspace: string, tool: string) => changeBar(workspace, (b) => withoutBarTool(b, tool));
export const removeFromFloatingBarEverywhere = (workspace: string, tool: string) =>
  changeBar(workspace, (b) => ({ ...b, tools: b.tools.filter((t) => t !== tool), ...(b.tabs ? { tabs: b.tabs.map((t) => ({ ...t, tools: t.tools.filter((x) => x !== tool) })) } : {}) }));
export const clearFloatingBar = (workspace: string) => { const bars = { ...useRibbonDock.getState().bars }; delete bars[workspace]; commit({ ...useRibbonDock.getState(), bars }); };

export const setFloatingBarClosed = (workspace: string, closed: boolean) => changeBar(workspace, (b) => withClosed(b, closed));

// ---- what a workspace keeps here, as one piece (a workspace copied, deleted, exported or imported)

/** What is kept for a workspace: where the ribbon stands, where the general tools rail stands, its floating toolbar. */
export interface WorkspaceDock { place?: RibbonPlace; railPlace?: 'left'; bar?: FloatingBar }

export function dockOf(s: RibbonDockState, workspace: string): WorkspaceDock {
  return { ...(s.place[workspace] ? { place: s.place[workspace] } : {}), ...(s.railPlace?.[workspace] ? { railPlace: s.railPlace[workspace] } : {}), ...(s.bars[workspace] ? { bar: s.bars[workspace] } : {}) };
}

/** A workspace's dock replaced by `d` (nothing: cleared). */
export function withDock(s: RibbonDockState, workspace: string, d: WorkspaceDock | null): RibbonDockState {
  const place = { ...s.place }, railPlace = { ...s.railPlace }, bars = { ...s.bars };
  delete place[workspace]; delete railPlace[workspace]; delete bars[workspace];
  if (d?.place) place[workspace] = d.place;
  if (d?.railPlace) railPlace[workspace] = d.railPlace;
  if (d?.bar) bars[workspace] = structuredClone(d.bar);
  return { place, railPlace, bars };
}

/** A dock read from a file: unreadable parts left out. */
export function readWorkspaceDock(raw: unknown): WorkspaceDock {
  const o = raw && typeof raw === 'object' ? raw as { place?: unknown; railPlace?: unknown; bar?: unknown } : {};
  const r = readDock({ place: { w: o.place }, railPlace: { w: o.railPlace }, bars: { w: o.bar } });
  return dockOf(r, 'w');
}

export const setDockOf = (workspace: string, d: WorkspaceDock | null) => commit(withDock(useRibbonDock.getState(), workspace, d));
