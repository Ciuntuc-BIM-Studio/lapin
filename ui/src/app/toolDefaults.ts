/**
 * "★ Use for new" (audit 24.12.2026 P13, forum topics 607 and 598): the project's defaults for new elements, set beside the type or
 * style list where the choice is made, kept on the project (`toolDefaults`, the engine's `project.setToolDefault`, one undo step)
 * and saved with it. Keys: `type:<IfcClass>` (a typed tool's type), `dimStyle`, `textStyle`, `hatch`, `lineType`, `sheetPaper` and
 * `sheetOrientation`, `wallExterior` (`left`). The engine itself gives a new wall, dimension, text, hatch or sheet made without
 * saying its own the default; the tools whose choice lives in the interface (the hatch pattern, the line type, the Wall tool's
 * exterior side, a typed tool's type) follow it through their seeds: set when a project opens, and when the default changes while
 * the tool still shows the one before. With none set, every tool starts as it always did.
 */

import { execute, useSession } from '../engine/session';
import type { NodeDto } from '../engine/protocol';
import { projectOf } from '../shell/nodeIndex';

export type ToolDefaults = Record<string, string>;
export const TYPE_PREFIX = 'type:';
export const typeKey = (cls: string): string => `${TYPE_PREFIX}${cls}`;

/** The defaults a project keeps (none: an empty object). */
export function toolDefaultsOf(nodes: ReadonlyMap<string, NodeDto>): ToolDefaults {
  const d = projectOf(nodes)?.props.toolDefaults;
  if (!d || typeof d !== 'object') return {};
  const out: ToolDefaults = {};
  for (const [k, v] of Object.entries(d as Record<string, unknown>)) if (typeof v === 'string' && v) out[k] = v;
  return out;
}

/** The open project's default for a key, or null. */
export const toolDefault = (key: string): string | null => toolDefaultsOf(useSession.getState().nodes)[key] ?? null;

/** The same as a hook: the component follows the project. */
export const useToolDefault = (key: string): string | null => useSession((s) => toolDefaultsOf(s.nodes)[key] ?? null);

/** Sets a default (null: the built-in one again), one undo step. */
export const setToolDefault = (key: string, value: string | null): Promise<unknown> => execute('project.setToolDefault', { key, value });

/** Several at once (a sheet's paper and orientation), one undo step. */
export const setToolDefaults = (values: Record<string, string | null>): Promise<unknown> => execute('project.setToolDefault', { values });

/**
 * What follows a default in the interface: told the default now (`value`, null when none), the one before (`was`) and whether a
 * project was just opened (`opened`: the session starts from the project's default, when it has one).
 */
export type Seed = (value: string | null, was: string | null, opened: boolean, key: string) => void;
const seeds = new Map<string, Seed>();

/** A seed for a key, or for every key starting with `type:` when given that prefix. Returns its removal. */
export function onToolDefault(key: string, seed: Seed): () => void {
  seeds.set(key, seed);
  return () => { if (seeds.get(key) === seed) seeds.delete(key); };
}

/**
 * A seed for a state the interface keeps: on opening, the project's default when it has one (else the state stays as it is); on a
 * change, the new default (or `builtin` when taken off) when the state still shows the one before, so a choice made since stays.
 */
export function follow<T extends string | null>(get: () => T, set: (v: T) => void, builtin: T): Seed {
  return (value, was, opened) => {
    if (opened) { if (value != null) set(value as T); return; }
    const now = get();
    if (now == null || now === (was ?? builtin)) set((value ?? builtin) as T);
  };
}

let lastProject: string | undefined;
let last: ToolDefaults = {};

/** Tells the seeds what changed (exported for the tests; the session's subscription calls it). */
export function syncToolDefaults(nodes: ReadonlyMap<string, NodeDto>): void {
  const id = projectOf(nodes)?.id;
  const now = toolDefaultsOf(nodes);
  const opened = id !== lastProject;
  if (!opened && JSON.stringify(now) === JSON.stringify(last)) return;
  const before = opened ? {} : last;
  lastProject = id;
  last = now;
  if (!id) return;
  for (const key of new Set([...Object.keys(now), ...Object.keys(before)])) {
    const value = now[key] ?? null;
    const was = before[key] ?? null;
    if (!opened && value === was) continue;
    const seed = seeds.get(key) ?? (key.startsWith(TYPE_PREFIX) ? seeds.get(TYPE_PREFIX) : undefined);
    try { seed?.(value, was, opened, key); } catch { /* a seed's tool may be gone; the others still follow */ }
  }
}

/** Forgets the project seen (the tests start each from none). */
export const resetToolDefaultsSync = (): void => { lastProject = undefined; last = {}; };

let prevNodes: ReadonlyMap<string, NodeDto> | null = null;
useSession.subscribe((s) => {
  if (s.nodes === prevNodes) return;
  prevNodes = s.nodes;
  syncToolDefaults(s.nodes);
});
