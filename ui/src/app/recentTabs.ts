/**
 * The ribbon tabs used last (audit P27): when the tab strip is too narrow for every tab, the two used last stay in sight beside the
 * current one and View, instead of "always the first ones" (a Structure tab used every day went under More ▾ at a laptop's width).
 * Kept per user in the browser's storage; the tab the app shows is noted whenever it changes.
 */

import { create } from 'zustand';
import { useUi } from './store';

const KEY = 'lapin.recentTabs';
/** How many of the tabs used last stay visible. */
export const RECENT_TABS = 2;

/** The list with a tab noted as used now: first, once, at most `RECENT_TABS` long. */
export const withRecentTab = (list: readonly string[], tab: string): string[] => [tab, ...list.filter((t) => t !== tab)].slice(0, RECENT_TABS);

function read(): string[] {
  try {
    const raw = JSON.parse(localStorage.getItem(KEY) ?? '[]');
    return Array.isArray(raw) ? raw.filter((t): t is string => typeof t === 'string').slice(0, RECENT_TABS) : [];
  } catch { return []; }
}

export const useRecentTabs = create<{ tabs: string[] }>(() => ({ tabs: read() }));

/** A tab used: the two last tabs, kept. */
export function noteTab(tab: string | null | undefined): void {
  if (!tab) return;
  const cur = useRecentTabs.getState().tabs;
  const next = withRecentTab(cur, tab);
  if (next.length === cur.length && next.every((t, i) => t === cur[i])) return;
  useRecentTabs.setState({ tabs: next });
  try { localStorage.setItem(KEY, JSON.stringify(next)); } catch { /* kept for this session */ }
}

let last = useUi.getState().tab;
useUi.subscribe((s) => { if (s.tab !== last) { last = s.tab; noteTab(s.tab); } });
