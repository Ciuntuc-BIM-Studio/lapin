/**
 * The ribbon that opens from its tab (View → Interface… → Ribbon → Opens from its tab; forum topic 523): how its band looks when it
 * opens (icons only, or large with names), and whether it is pinned. Unpinned, the band opens over the view from a tab and folds after
 * a tool, on Escape or on a click elsewhere; pinned, it stays open under the tabs, as the other two choices have it. Kept per user in
 * the browser's storage, apart from the interface's parts (a preset does not change it).
 */

import { create } from 'zustand';

export interface RibbonOpen {
  /** How the band looks when it opens. */
  opened: 'icons' | 'large';
  /** The band stays open under the tabs. */
  pinned: boolean;
}

export const RIBBON_OPEN_DEFAULT: RibbonOpen = { opened: 'icons', pinned: false };

const KEY = 'lapin.ribbonOpen';

/** The settings from what was kept; anything unreadable left out. */
export function readRibbonOpen(stored: unknown): RibbonOpen {
  const o = stored as Partial<RibbonOpen> | null;
  if (!o || typeof o !== 'object') return { ...RIBBON_OPEN_DEFAULT };
  return { opened: o.opened === 'large' ? 'large' : 'icons', pinned: o.pinned === true };
}

function readStored(): unknown {
  try { const raw = localStorage.getItem(KEY); return raw ? JSON.parse(raw) : null; } catch { return null; }
}

export const useRibbonOpen = create<RibbonOpen>(() => readRibbonOpen(readStored()));

export function setRibbonOpen(patch: Partial<RibbonOpen>): void {
  useRibbonOpen.setState(patch);
  const { opened, pinned } = useRibbonOpen.getState();
  try { localStorage.setItem(KEY, JSON.stringify({ opened, pinned })); } catch { /* kept for this session */ }
}
