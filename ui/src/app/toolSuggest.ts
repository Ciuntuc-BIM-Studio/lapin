/**
 * Suggested tools for the floating toolbar (decisions 1471-1473, forum topic 354): what the user most often presses next, learned
 * from their own use and kept on this computer only (no telemetry, nothing is sent). Two contexts are counted: the kind of the
 * element selected when a tool is pressed ("with a wall selected: Move, Copy"), and the tool pressed before ("after Wall: Door").
 * Until something is learned, a general set for a selection (Move, Copy, Rotate). Off by default (Preferences / View → Interface…),
 * and resettable.
 */

import { create } from 'zustand';

type Counts = Record<string, Record<string, number>>;
export interface Learned { sel: Counts; after: Counts }
export const NOTHING_LEARNED: Learned = { sel: {}, after: {} };

const KEY = 'lapin.toolSuggest';
/** Tools kept per context; the least used leave first. */
const KEPT = 16;
/** The general set offered for a selection before anything is learned (general BIM logic). */
export const DEFAULT_FOR_SELECTION = ['modify.move', 'modify.copy', 'modify.rotate'];

export interface SuggestContext { sel: string | null; last: string | null }

function bump(c: Counts, ctx: string, tool: string): Counts {
  const row = { ...(c[ctx] ?? {}) };
  row[tool] = (row[tool] ?? 0) + 1;
  const kept = Object.entries(row).sort((a, b) => b[1] - a[1]).slice(0, KEPT);
  return { ...c, [ctx]: Object.fromEntries(kept) };
}

/** A tool pressed in a context: counted for the selection's kind, and after the tool pressed before it. */
export function learn(l: Learned, ctx: SuggestContext, tool: string): Learned {
  return {
    sel: ctx.sel ? bump(l.sel, ctx.sel, tool) : l.sel,
    after: ctx.last && ctx.last !== tool ? bump(l.after, ctx.last, tool) : l.after,
  };
}

/** The tools to suggest in a context: most used first (both contexts added up), never those in `exclude`, the general set filling what is left. */
export function suggest(l: Learned, ctx: SuggestContext, opts: { exclude?: readonly string[]; n?: number; known?: (id: string) => boolean } = {}): string[] {
  const n = opts.n ?? 4;
  const score = new Map<string, number>();
  for (const row of [ctx.sel ? l.sel[ctx.sel] : undefined, ctx.last ? l.after[ctx.last] : undefined]) {
    for (const [t, c] of Object.entries(row ?? {})) score.set(t, (score.get(t) ?? 0) + c);
  }
  const ok = (t: string) => !opts.exclude?.includes(t) && (opts.known?.(t) ?? true);
  const learned = [...score].filter(([t]) => ok(t)).sort((a, b) => b[1] - a[1] || a[0].localeCompare(b[0])).map(([t]) => t);
  const out = learned.slice(0, n);
  if (ctx.sel) for (const t of DEFAULT_FOR_SELECTION) if (out.length < n && !out.includes(t) && ok(t)) out.push(t);
  return out;
}

/** What was kept; anything unreadable is left out. */
export function readLearned(raw: unknown): Learned {
  const read = (v: unknown): Counts => {
    const out: Counts = {};
    if (!v || typeof v !== 'object') return out;
    for (const [k, row] of Object.entries(v as Record<string, unknown>)) {
      if (!row || typeof row !== 'object') continue;
      const r: Record<string, number> = {};
      for (const [t, c] of Object.entries(row as Record<string, unknown>)) if (typeof c === 'number' && c > 0 && Number.isFinite(c)) r[t] = Math.floor(c);
      if (Object.keys(r).length) out[k] = r;
    }
    return out;
  };
  const o = raw as { sel?: unknown; after?: unknown } | null;
  return o && typeof o === 'object' ? { sel: read(o.sel), after: read(o.after) } : NOTHING_LEARNED;
}

function stored(): unknown {
  try { const r = localStorage.getItem(KEY); return r ? JSON.parse(r) : null; } catch { return null; }
}

export const useLearned = create<Learned>(() => readLearned(stored()));

function keep(l: Learned): void {
  useLearned.setState(l, true);
  try { localStorage.setItem(KEY, JSON.stringify(l)); } catch { /* kept for this session */ }
}

let lastTool: string | null = null;

/** The context now: the kind of the selected element and the tool pressed last. Set by the app (it knows the session). */
let contextOf: () => SuggestContext = () => ({ sel: null, last: lastTool });
export const setSuggestContext = (f: (last: string | null) => SuggestContext) => { contextOf = () => f(lastTool); };
export const currentContext = (): SuggestContext => contextOf();

/** A tool was pressed (platform/modules.ts `activate`). Counted only while suggesting is on, so nothing is kept for those who did not ask. */
export function recordToolUse(tool: string, on: boolean): void {
  const ctx = contextOf();
  if (on) keep(learn(useLearned.getState(), ctx, tool));
  lastTool = tool;
}

/** Forget everything learned. */
export function resetLearned(): void {
  keep(NOTHING_LEARNED);
  lastTool = null;
}
