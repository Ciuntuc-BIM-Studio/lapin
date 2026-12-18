/**
 * Drafting views (forum topic 548 post #5, Revit's Drafting View; decision PLACEHOLDER-DRAFTVIEW): a drawing space of its own,
 * apart from every level, for details drawn by hand with the Draft and Annotate tools, placed on sheets like any view. Made from
 * the project browser's Drafting views (+) or View → Drafting view; opened in the drawing pane. References are drafting views too,
 * flagged as such: they stay under References and are not these.
 */

import { notify, useUi } from '../app/store';
import { execute } from '../engine/session';
import type { NodeDto } from '../engine/protocol';
import { isDraftingView } from './browserSets';

export { isDraftingView };

/** The tooltip of the commands that make one. */
export const NEW_DRAFTING_VIEW_HINT = 'A new drafting view: a drawing space of its own, apart from every level, for details drawn by hand';

/** The drafting views of the project, by name. */
export function draftingViews(nodes: ReadonlyMap<string, NodeDto>): NodeDto[] {
  return [...nodes.values()].filter(isDraftingView).sort((a, b) => a.name.localeCompare(b.name));
}

/** The arguments of `view.create` for a new drafting view (the engine names it "Drafting view N", 1:20 unless a scale is given). */
export function draftingViewArgs(discipline?: string | null, scale?: number | null): Record<string, unknown> {
  return { kind: 'drafting', ...(discipline ? { discipline } : {}), ...(scale && scale > 0 ? { scale } : {}) };
}

/** A new drafting view, made in one undo step and opened in the drawing pane; its id, or null when none was made. */
export async function newDraftingView(discipline?: string | null): Promise<string | null> {
  const r = (await execute('view.create', draftingViewArgs(discipline))) as { id?: string } | null;
  if (!r?.id) return null;
  useUi.setState({ view: 'drawing', drawingViewId: r.id, selection: r.id, selected: [r.id] });
  notify('A new drafting view: draw a detail in it with the Draft and Annotate tools, then place it on a sheet.');
  return r.id;
}
