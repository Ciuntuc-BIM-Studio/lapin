/**
 * An element's views (decision 579): the views of it the project has and the ones it can have (its front, top, sections at a
 * station, iso, a module's own roles), asked of the engine (`elementView.roles`). Right-click an element → Element views…:
 * one chosen opens, a new one is made first (`elementView.create`, one undo step).
 */

import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { ask, choiceField } from '../../shell/AskBox';

export interface ElementViewRoles {
  roles: { role: string; title: string }[];
  views: { id: string; role: string; name: string }[];
}

/**
 * The choices the ask lists: the views it has first, by their names (opened), then each role it has no view of yet, by the
 * role's title (made): a phrase alone, so the interface's language takes it.
 */
export function elementViewChoices(r: ElementViewRoles): { value: string; label: string }[] {
  const had = new Set(r.views.map((v) => v.role));
  return [
    ...r.views.map((v) => ({ value: `view:${v.id}`, label: v.name })),
    ...r.roles.filter((x) => !had.has(x.role)).map((x) => ({ value: `role:${x.role}`, label: x.title })),
  ];
}

/** A view opened where it is drawn: an iso in the 3D view, the others as drawings. */
function open(id: string): void {
  const kind = useSession.getState().nodes.get(id)?.props.kind;
  if (kind === '3d') useUi.setState({ view: '3d', view3dId: id, selection: id, selected: [id] });
  else useUi.setState({ view: 'drawing', drawingViewId: id, selection: id, selected: [id] });
}

/** Element views… for one element: the ask, then the view opened (made first when it is a new one). */
export async function openElementViews(element: string): Promise<void> {
  const r = await query<ElementViewRoles>('elementView.roles', { id: element });
  if (!r) return;
  const choices = elementViewChoices(r);
  if (!choices.length) { notify('This element has no views of its own.'); return; }
  const v = await ask('Element views', [choiceField('pick', 'View', choices[0].value, choices)]);
  if (!v) return;
  const pick = String(v.pick);
  if (pick.startsWith('view:')) { open(pick.slice(5)); return; }
  const made = await execute('elementView.create', { element, role: pick.slice(5) }) as { id?: string } | null;
  if (made?.id && !useSession.getState().error) open(made.id);
}
