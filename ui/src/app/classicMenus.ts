/**
 * The Info bar layout's Classic menus (docs/plan-archicad-interface.md, A5): the one choice they add to the layout, whether the
 * menus stand INSTEAD of the ribbon. Off by default: a menu bar under a ribbon is a menu inside a menu (forum topic 539), so the
 * ribbon is hidden only when the user chooses it, and the choice is undone from the menu bar itself (Window → Show the ribbon).
 * Kept in the browser's storage, apart from the layout's own (app/layoutStyle.ts) so that file stays the framework's.
 */

import { create } from 'zustand';
import { layoutPartOn, useLayoutStyle, type LayoutStyleState } from './layoutStyle';

export interface ClassicMenusState {
  /** The ribbon's tabs and bands hidden while the menus are shown (the user's choice; off by default). */
  insteadOfRibbon: boolean;
}

export const CLASSIC_MENUS_DEFAULT: ClassicMenusState = { insteadOfRibbon: false };

/** The choice from what was kept; anything unreadable is the default (the ribbon stays). */
export function readClassicMenus(stored: unknown): ClassicMenusState {
  const o = stored as { insteadOfRibbon?: unknown } | null;
  return { insteadOfRibbon: !!o && typeof o === 'object' && o.insteadOfRibbon === true };
}

/**
 * Whether the menus replace the ribbon now: the layout on, its Classic menus part shown, and the choice made. Turning the part or
 * the layout off brings the ribbon back at once, so the choice can never leave a window without either.
 */
export function menusReplaceRibbon(layout: LayoutStyleState, s: ClassicMenusState): boolean {
  return s.insteadOfRibbon && layoutPartOn(layout, 'classicMenus');
}

const KEY = 'lapin.classicMenus';

function readStored(): unknown {
  try { const raw = localStorage.getItem(KEY); return raw ? JSON.parse(raw) : null; } catch { return null; }
}

export const useClassicMenus = create<ClassicMenusState>(() => readClassicMenus(readStored()));

export function setMenusInsteadOfRibbon(on: boolean): void {
  useClassicMenus.setState({ insteadOfRibbon: on });
  try { localStorage.setItem(KEY, JSON.stringify({ insteadOfRibbon: on })); } catch { /* kept for this session */ }
}

/** Whether the menus replace the ribbon now, as a React hook. */
export function useMenusInsteadOfRibbon(): boolean {
  const layout = useLayoutStyle();
  const s = useClassicMenus();
  return menusReplaceRibbon(layout, s);
}
