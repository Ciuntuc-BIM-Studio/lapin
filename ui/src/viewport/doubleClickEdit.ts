/**
 * A double click on an element opens the edit mode natural to it (forum topic 383, decision 1167), the same rule in a plan, a
 * section or elevation and the 3D view:
 *
 * - inside an edit mode (a group, a part, an MEP system…), a double click on empty space or on what lies outside it leaves it,
 *   as Esc and Done do;
 * - an array's item opens the array (docs/plan-array-groups.md, decision 1183), a group's member the group (docs/groups.md), so a
 *   component's instance too; a view's mark in a plan or a drawing opens its view;
 * - then each module's handlers (`doubleClickHandlers`, platform/scope.ts): Studio's a floor's, a ceiling's, an opening's, a drawn
 *   room's, a platform's or a hardscape's outline as a sketch, and a solid or part in its edit mode; architecture's a roof's or
 *   a balcony's configurator, a stair's sketch or type, a curtain wall's panels, a door's or window's type; civil's a terrain's
 *   points;
 * - a placed symbol opens its symbol in the Symbol Editor (a built-in one as a copy in the project, in-app idea #291);
 * - in a plan or a drawing, a dimension's value, a text's or a tag's words, a table's editor (dimensionEdit.ts).
 *
 * Preferences → Mouse turns the new ones off (`doubleClickEdits`): a group, a view, a dimension and a Studio solid open as before.
 */

import type { Vec2 } from '../platform/module';
import { useSession } from '../engine/session';
import { useUi } from '../app/store';
import { usePrefs } from '../app/prefs';
import { openGroupOf } from '../platform/groups';
import { openArrayOf } from '../platform/arrays';
import { doubleClickHandlers, exitScope, useScope, type DoubleClickView } from '../platform/scope';
import { openPickedView } from './openView';
import { editDimension } from './dimensionEdit';
import { placedSymbolOf } from '../modules/core/symbols/symbolModel';

/** Whether a double click opens the elements' own edit modes (Preferences → Mouse; on by default). */
export const doubleClickEditsOn = (): boolean => usePrefs.getState().doubleClickEdits !== false;

/** The double click on `id` (null: on nothing) in a view, `at` where it was (model coordinates, a plan or a drawing). True when it did something. */
export function doubleClickEdit(id: string | null, view: DoubleClickView, at?: Vec2): boolean {
  const node = id ? useSession.getState().nodes.get(id) : undefined;
  const scope = useScope.getState().scope;
  // Inside an edit mode: on nothing, or on what is outside it, the mode is left (unless it holds Esc itself: a part's sketch).
  if (scope && doubleClickEditsOn() && (!node || !scope.includes(node)) && !scope.holdsEsc?.() && !useUi.getState().tool) {
    void exitScope();
    return true;
  }
  // An array's item opens the array (decision 1183), before its group: an array of groups is opened whole.
  if (id && openArrayOf(id)) return true;
  if (id && openGroupOf(id)) return true;
  if (id && view !== '3d' && openPickedView(id)) return true;
  // A placed symbol opens its symbol in the Symbol Editor (in-app idea #291).
  const symbolId = placedSymbolOf(node);
  if (id && symbolId && view !== '3d' && doubleClickEditsOn()) { void import('../modules/core/symbols/symbolEdit').then((m) => m.editPlacedSymbol(id, symbolId)); return true; }
  for (const h of doubleClickHandlers) if (h(id, view)) return true;
  if (id && view !== '3d') { void editDimension(id, at); return true; }
  return false;
}
