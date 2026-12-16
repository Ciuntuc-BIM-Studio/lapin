/**
 * Trace (forum topics 436 and 270; docs/plan-trace-reference.md, stage 2), after Archicad's Trace & Reference: one key, or the
 * Trace button in the plan's bar, shows or hides the plan's reference (its underlay) without changing the project, so a glance
 * at the storey below costs no clicks and no undo step; another key steps the reference through the level below, the level
 * above and none (kept with the plan, one undo step, as the Underlay list does). One reference at a time, as the forum asked.
 * The reference may be a level (its plan as shown) or any other plan view (stage 4).
 */

import { create } from 'zustand';
import type { NodeDto } from '../engine/protocol';

/** The plans whose reference is hidden by Trace, by their key (the plan view's id, else `plan:<storey>`): this session only. */
export const useTraceRef = create<{ off: Record<string, true>; toggleN: number; cycleN: number }>(() => ({ off: {}, toggleN: 0, cycleN: 0 }));

export const traceShown = (key: string): boolean => !useTraceRef.getState().off[key];

/** Trace on or off for a plan: its reference hidden or shown again, nothing kept in the project. */
export function toggleTrace(key: string): void {
  useTraceRef.setState((s) => {
    const off = { ...s.off };
    if (off[key]) delete off[key]; else off[key] = true;
    return { off };
  });
}

/** Asked by the keys (app.trace, app.traceCycle): the plan in front acts on them. */
export const requestTraceToggle = (): void => useTraceRef.setState((s) => ({ toggleN: s.toggleN + 1 }));
export const requestTraceCycle = (): void => useTraceRef.setState((s) => ({ cycleN: s.cycleN + 1 }));

/** The levels by height. */
export function storeysByHeight(nodes: ReadonlyMap<string, NodeDto>): NodeDto[] {
  return [...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey').sort((a, b) => Number(a.props.elevation ?? 0) - Number(b.props.elevation ?? 0));
}

/** The level right below or right above a level, or null at the bottom or the top. */
export function neighbourStorey(storeys: readonly NodeDto[], storeyId: string, dir: 'below' | 'above'): string | null {
  const i = storeys.findIndex((s) => s.id === storeyId);
  if (i < 0) return null;
  const j = dir === 'below' ? i - 1 : i + 1;
  return storeys[j]?.id ?? null;
}

/**
 * The reference a cycle steps to: from none (or a view, or a level that is neither neighbour) to the level below, from below to
 * above, from above to none; a neighbour missing (the lowest or the highest level) is skipped.
 */
export function nextTraceReference(storeys: readonly NodeDto[], storeyId: string, current: string | null): string | null {
  const below = neighbourStorey(storeys, storeyId, 'below');
  const above = neighbourStorey(storeys, storeyId, 'above');
  const order: (string | null)[] = [null, below, above].filter((x, i) => i === 0 || x != null);
  const at = current == null ? 0 : order.indexOf(current);
  if (at < 0) return order[1] ?? null;
  return order[(at + 1) % order.length] ?? null;
}

/** Whether an id names a view (a plan view as the reference, stage 4) rather than a level. */
export const isViewReference = (nodes: ReadonlyMap<string, NodeDto>, id: string): boolean => nodes.get(id)?.type === 'LapinView';

/**
 * The views a plan may take as its reference besides the levels (stage 4): the other plan views (not site plans) and the
 * references (drafting views made as references), by name.
 */
export function referenceViews(nodes: ReadonlyMap<string, NodeDto>, own: string | null): NodeDto[] {
  return [...nodes.values()].filter((n) => n.type === 'LapinView' && n.id !== own && typeof n.props.site !== 'string'
    && ((n.props.kind ?? 'plan') === 'plan' || (n.props.kind === 'drafting' && n.props.reference === true)))
    .sort((a, b) => a.name.localeCompare(b.name));
}
