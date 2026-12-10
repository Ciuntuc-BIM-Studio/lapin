/**
 * What the command line remembers (docs/plan-ui-consolidation.md, T6): the last commands run (kept for this user in the
 * browser's storage), the height of its log, and the state of its suggestion list. No engine and no network.
 */

import { create } from 'zustand';
import type { Candidate } from './suggest';

// ─── History ───────────────────────────────────────────────────────────────

/** A command that ran: its key, the word that types it ('' when none does), the name it was shown by. */
export interface HistoryEntry { key: string; text: string; label: string }

export const HISTORY_MAX = 50;
const HISTORY_KEY = 'lapin.cmdline.history';

/** What was kept: well-formed entries only, newest first, one per key, at most `HISTORY_MAX`. */
export function readHistory(stored: unknown): HistoryEntry[] {
  if (!Array.isArray(stored)) return [];
  const out: HistoryEntry[] = [];
  for (const e of stored) {
    if (!e || typeof e !== 'object') continue;
    const { key, text, label } = e as Record<string, unknown>;
    if (typeof key !== 'string' || !key || typeof label !== 'string') continue;
    if (out.some((x) => x.key === key)) continue;
    out.push({ key, text: typeof text === 'string' ? text : '', label });
  }
  return out.slice(0, HISTORY_MAX);
}

/** A command run: first in the list, once. */
export const withEntry = (list: readonly HistoryEntry[], entry: HistoryEntry, max = HISTORY_MAX): HistoryEntry[] =>
  [entry, ...list.filter((x) => x.key !== entry.key)].slice(0, max);

/** The entry an up or down arrow reaches from position `at` (null: the line as typed, before the newest), among those that can be typed. */
export function walkHistory(list: readonly HistoryEntry[], at: number | null, dir: 'older' | 'newer'): { at: number | null; text: string } {
  const typed = list.filter((e) => e.text);
  if (!typed.length) return { at: null, text: '' };
  if (dir === 'older') { const n = at === null ? 0 : Math.min(typed.length - 1, at + 1); return { at: n, text: typed[n].text }; }
  if (at === null || at === 0) return { at: null, text: '' };
  return { at: at - 1, text: typed[at - 1].text };
}

function readStored(key: string): unknown {
  try { const raw = localStorage.getItem(key); return raw ? JSON.parse(raw) : null; } catch { return null; }
}
function keep(key: string, value: unknown): void {
  try { localStorage.setItem(key, JSON.stringify(value)); } catch { /* kept for this session */ }
}

export const useCmdHistory = create<{ list: HistoryEntry[] }>(() => ({ list: readHistory(readStored(HISTORY_KEY)) }));

export function noteCommand(entry: HistoryEntry): void {
  const list = withEntry(useCmdHistory.getState().list, entry);
  useCmdHistory.setState({ list });
  keep(HISTORY_KEY, list);
}

export function clearCommandHistory(): void {
  useCmdHistory.setState({ list: [] });
  keep(HISTORY_KEY, []);
}

// ─── Height ────────────────────────────────────────────────────────────────

/** One row of the log (12px text at 1.45). */
export const ROW_PX = 17.4;
export const MIN_ROWS = 1;
/** As it was before the height could be changed: two rows. */
export const DEFAULT_ROWS = 2;
/** The room the prompt row and the line's padding take under the log. */
const PROMPT_PX = 34;
/** The most of the window the whole line may take. */
export const MAX_SHARE = 0.4;
const HEIGHT_KEY = 'lapin.cmdline.height';

export const minLogPx = (): number => ROW_PX * MIN_ROWS;
export const defaultLogPx = (): number => ROW_PX * DEFAULT_ROWS;
/** The tallest the log may be in a window `windowPx` high: the line, prompt included, stays within 40% of it (never under the minimum). */
export const maxLogPx = (windowPx: number): number => Math.max(minLogPx(), Math.floor(windowPx * MAX_SHARE - PROMPT_PX));

/** A height kept within the minimum and the most the window allows. */
export function clampLogPx(px: number, windowPx: number): number {
  if (!Number.isFinite(px)) return defaultLogPx();
  return Math.round(Math.min(maxLogPx(windowPx), Math.max(minLogPx(), px)) * 10) / 10;
}

/** The stored height, or the default. */
export function readLogPx(stored: unknown, windowPx: number): number {
  return typeof stored === 'number' ? clampLogPx(stored, windowPx) : defaultLogPx();
}

const windowHeight = (): number => (typeof window === 'undefined' ? 900 : window.innerHeight);

export const useCmdHeight = create<{ px: number }>(() => ({ px: readLogPx(readStored(HEIGHT_KEY), windowHeight()) }));

/** Sets the height (kept within the window); `persist` false while a drag is under way. */
export function setLogPx(px: number, persist = true): void {
  const v = clampLogPx(px, windowHeight());
  useCmdHeight.setState({ px: v });
  if (persist) keep(HEIGHT_KEY, v);
}

export const resetLogPx = (): void => setLogPx(defaultLogPx());
/** The number of rows a height is, as the separator's value says it. */
export const rowsOf = (px: number): number => Math.max(MIN_ROWS, Math.round(px / ROW_PX));

// ─── The suggestion list ───────────────────────────────────────────────────

interface SuggestState {
  /** The rows shown now (empty: no list). */
  list: Candidate[];
  /** The row chosen by the arrows (-1: none; Enter then runs what is typed). */
  chosen: number;
  /** Where the arrows are in the history, when they walk it (null: not walking). */
  walk: number | null;
}

export const useSuggest = create<SuggestState>(() => ({ list: [], chosen: -1, walk: null }));

/** Set by the suggestion source: notes a typed word that is exactly a command in the history (called when Enter runs it). */
let typedRecorder: (text: string) => void = () => undefined;
export const setTypedRecorder = (f: (text: string) => void): void => { typedRecorder = f; };
export const recordTyped = (text: string): void => typedRecorder(text);

/** What was last put in the line by this module: a change of the line from anywhere else ends the arrows' choice and walk. */
let ownText: string | null = null;
export const noteOwnText = (text: string | null): void => { ownText = text; };
export const ownedText = (): string | null => ownText;
