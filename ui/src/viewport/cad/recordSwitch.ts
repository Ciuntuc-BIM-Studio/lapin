/**
 * Record constraints (decision 3804, docs/plan-unified-modelling.md §4.5, stage U6): whether a shape drawn now keeps, as
 * constraints, what the inference found. One switch on the command line (CNSTR), on the Draft and Studio tabs' Constraints groups
 * and on the sketch bar, read for the place in front:
 *
 * - a **sketch**: a board of the sketch canvas (a part's, an outline's), a view whose drafts build a Studio solid, a view that
 *   already has constraints, or drawing with a role. It records as before, on by default (`constrainWhileDrawing`);
 * - **plain Draft**: any other view's drafts (a plan, a section, an elevation, a reference plane). Off by default (§10 answer 9:
 *   `recordConstraintsDraft`), so a CAD drawing does not fill with constraints and plain Draft draws exactly as before.
 */

import { setPrefs, usePrefs } from '../../app/prefs';
import { useSession } from '../../engine/session';
import { sketchViews } from './recorded';
import { viewHasConstraints } from './sketchStore';

export type RecordPlace = 'sketch' | 'draft';

/** The place a view is for Record constraints. */
export function recordPlace(viewId: string | null | undefined, role?: string | null): RecordPlace {
  if (!viewId) return 'draft';
  return viewHasConstraints(viewId) || !!role || sketchViews(useSession.getState().nodes.values()).has(viewId) ? 'sketch' : 'draft';
}

/** Whether drawing on the view now records constraints. */
export function recordsConstraints(viewId: string | null | undefined, role?: string | null): boolean {
  const p = usePrefs.getState();
  return recordPlace(viewId, role) === 'sketch' ? p.constrainWhileDrawing : p.recordConstraintsDraft;
}

/** The switch turned for the place of the view: the new state. */
export function switchRecordConstraints(viewId: string | null | undefined, role?: string | null): boolean {
  const on = !recordsConstraints(viewId, role);
  if (recordPlace(viewId, role) === 'sketch') setPrefs({ constrainWhileDrawing: on });
  else setPrefs({ recordConstraintsDraft: on });
  return on;
}
