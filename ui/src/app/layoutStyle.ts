/**
 * The optional interface layouts (docs/plan-archicad-interface.md, decision 3759): an arrangement of extra parts around
 * the view, chosen per user in View → Interface… and off by default, so the Lapin interface stays exactly as it is until
 * a user turns one on. The first is the **Info bar layout** (a provisional name, plan §6): the tool's settings in a bar
 * under the ribbon (A2), and later a tool column (A3), a project map (A4) and classic menus (A5). Nothing here touches a
 * project: it is kept in the browser's storage, as the interface's other settings (the desktop app and the browser apart),
 * apart from the interface's parts, so a mode (Comfortable, Flow…) never changes it.
 *
 * Extension points for the later stages:
 * - a part is one entry of `LAYOUT_PARTS` (its id in `LayoutPartId`, its name, a line of what it does, where it mounts);
 * - its component is registered in `shell/layoutParts.tsx` (`LAYOUT_COMPONENTS`); a part without one is not offered;
 * - the shell draws a `<LayoutSlot at=… />` at each mount (`LayoutMount`); a part that changes other pieces (the tool column
 *   hiding the ribbon) asks `layoutPartOn(state, id)` / `useLayoutPart(id)` where those pieces are drawn.
 */

import { create } from 'zustand';

/** The parts a layout can turn on, in the plan's order (A2 Info bar, A3 Tool column, A4 Project map, A5 Classic menus). */
export type LayoutPartId = 'infoBar' | 'toolColumn' | 'projectMap' | 'classicMenus';

/**
 * Where a part is drawn: `aboveRibbon` (a menu bar over the ribbon), `underRibbon` (a band across the window between the
 * ribbon and the view), `leftEdge` (a column at the window's left edge, beside the quick tools' rail), `sidePanel` (in the
 * project browser's column).
 */
export type LayoutMount = 'aboveRibbon' | 'underRibbon' | 'leftEdge' | 'sidePanel';

export interface LayoutPartDef {
  id: LayoutPartId;
  /** Its name and one line of what it does (English; the i18n tables hold the translations). */
  label: string;
  note: string;
  mount: LayoutMount;
  /** The plan's stage that builds it. */
  stage: 'A2' | 'A3' | 'A4' | 'A5';
  /** On when the layout is turned on and the user has not chosen for this part. */
  byDefault: boolean;
}

export const LAYOUT_PARTS: readonly LayoutPartDef[] = [
  { id: 'infoBar', label: 'Info bar', note: 'The active tool\'s type, sizes and method, or the selection\'s main fields, in one bar under the ribbon.', mount: 'underRibbon', stage: 'A2', byDefault: true },
  { id: 'toolColumn', label: 'Tool column', note: 'The tools grouped by task in a column at the window\'s left edge.', mount: 'leftEdge', stage: 'A3', byDefault: true },
  { id: 'projectMap', label: 'Project map', note: 'The project\'s storeys, views and sheets in one panel.', mount: 'sidePanel', stage: 'A4', byDefault: true },
  { id: 'classicMenus', label: 'Classic menus', note: 'File, Edit, View, Design, Document… as menus over the ribbon.', mount: 'aboveRibbon', stage: 'A5', byDefault: false },
];

export const LAYOUT_PART_IDS: readonly LayoutPartId[] = LAYOUT_PARTS.map((p) => p.id);

/** The layouts offered; one for now. */
export type LayoutStyleId = 'infoBar';
export const LAYOUT_STYLES: readonly { id: LayoutStyleId; label: string; note: string }[] = [
  { id: 'infoBar', label: 'Info bar layout', note: 'The active tool\'s settings in one bar over the view, beside the ribbon and the command line, which stay as they are.' },
];

export interface LayoutStyleState {
  /** The layout on, or null: the Lapin interface as it is (the default). */
  style: LayoutStyleId | null;
  /** The user's own choice per part; a part not chosen takes its `byDefault`. */
  parts: Partial<Record<LayoutPartId, boolean>>;
  /** The Info bar folded to its tool's name (A2). */
  infoBarFolded: boolean;
}

export const LAYOUT_STYLE_DEFAULT: LayoutStyleState = { style: null, parts: {}, infoBarFolded: false };

/** Whether a part is on now: the layout on, and the part chosen (or on by default). */
export function layoutPartOn(s: LayoutStyleState, id: LayoutPartId): boolean {
  if (!s.style) return false;
  const chosen = s.parts[id];
  return chosen ?? LAYOUT_PARTS.find((p) => p.id === id)?.byDefault ?? false;
}

/** The settings from what was kept; anything unreadable left out (an unknown style or part is the default). */
export function readLayoutStyle(stored: unknown): LayoutStyleState {
  const o = stored as { style?: unknown; parts?: unknown; infoBarFolded?: unknown } | null;
  if (!o || typeof o !== 'object') return { ...LAYOUT_STYLE_DEFAULT, parts: {} };
  const style = LAYOUT_STYLES.some((l) => l.id === o.style) ? o.style as LayoutStyleId : null;
  const parts: Partial<Record<LayoutPartId, boolean>> = {};
  if (o.parts && typeof o.parts === 'object') {
    for (const [k, v] of Object.entries(o.parts as Record<string, unknown>)) if (LAYOUT_PART_IDS.includes(k as LayoutPartId) && typeof v === 'boolean') parts[k as LayoutPartId] = v;
  }
  return { style, parts, infoBarFolded: o.infoBarFolded === true };
}

const KEY = 'lapin.layoutStyle';

function readStored(): unknown {
  try { const raw = localStorage.getItem(KEY); return raw ? JSON.parse(raw) : null; } catch { return null; }
}

export const useLayoutStyle = create<LayoutStyleState>(() => readLayoutStyle(readStored()));

export function setLayoutStyle(patch: Partial<LayoutStyleState>): void {
  useLayoutStyle.setState(patch);
  const { style, parts, infoBarFolded } = useLayoutStyle.getState();
  try { localStorage.setItem(KEY, JSON.stringify({ style, parts, infoBarFolded })); } catch { /* kept for this session */ }
}

/** The layout turned on (a style) or off (null): the parts keep the user's choices for next time. */
export const chooseLayoutStyle = (style: LayoutStyleId | null): void => setLayoutStyle({ style });

/** One part shown or hidden within the layout. */
export const showLayoutPart = (id: LayoutPartId, on: boolean): void => setLayoutStyle({ parts: { ...useLayoutStyle.getState().parts, [id]: on } });

/** Whether a part is on now, as a React hook. */
export const useLayoutPart = (id: LayoutPartId): boolean => useLayoutStyle((s) => layoutPartOn(s, id));
