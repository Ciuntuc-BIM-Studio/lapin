/**
 * SAVEPART and EXPLODEPART (docs/plan-unified-modelling.md §4.6, stage U7, decision 3805; Rhino's Block and ExplodeBlock): the
 * selection made in place becomes one placed part (`studio.partFromSelection`, asked in the Save as part dialog), and a placed
 * part goes back to plain Studio solids and elements (`studio.explodePart`). The ribbon, the right-click menu and the command
 * line start the same two.
 */

import { create } from 'zustand';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { t as tr } from '../../i18n';
import { cadLog, registerCommand, type Step } from '../../viewport/cad/session';
import { tp } from '../../viewport/cad/prompts';
import { explodePlacedParts } from '../../viewport/cad/vocabulary';
import { explodeMeansPart, placedPartsOf, explodedSelection, extras, type ExplodedPart } from './savePartModel';

/** What the Save as part dialog works on: the selection and the origin picked (null: the selection's lowest corner). */
export const useSavePart = create<{ request: { ids: string[]; origin: [number, number] | null } | null }>(() => ({ request: null }));

function openDialog(ids: string[], origin: [number, number] | null): null {
  useSavePart.setState({ request: { ids, origin } });
  useUi.setState({ dialog: 'savePart' });
  return null;
}

/** The origin step: a click gives the point, Enter the lowest corner of the selection. */
function originStep(ids: string[]): Step {
  return {
    prompt: tr("Specify the part's origin <lowest corner>:"), want: 'point',
    point: (p) => openDialog(ids, [p.x, p.y]),
    enter: () => openDialog(ids, null),
  };
}

/** SAVEPART: the selection (else a notice), then the origin, then the dialog. */
export function startSavePart(): Step | null {
  const ids = useUi.getState().selected.filter((id) => useSession.getState().nodes.has(id));
  if (!ids.length) { const m = tr('Select the solids, closed drafts or elements to save as a part first.'); cadLog(m); notify(m); return null; }
  return originStep(ids);
}

/** Explode part: one undo step for the parts given; the solids and members made are selected. */
export async function explodeParts(ids: string[]): Promise<void> {
  const r = await execute('studio.explodePart', { ids }) as ExplodedPart | null;
  if (!r) { const e = useSession.getState().error; if (e) notify(e); return; }
  const made = explodedSelection(r);
  if (made.length) useUi.setState({ selected: made, selection: made[made.length - 1] ?? null });
  const { fixed, notes } = extras(r);
  const says = [tp('Part exploded into {0} solids and {1} elements.', String(r.ids?.length ?? 0), String(r.members?.length ?? 0))];
  if (fixed.length) says.push(tp('Kept as fixed bodies (their shape could not be read back as a sketch): {0}', fixed.join(', ')));
  says.push(...notes);
  notify(says.join(' '));
  says.forEach(cadLog);
}

/** EXPLODEPART: the placed parts selected (else a notice). */
export function startExplodePart(): null {
  const nodes = useSession.getState().nodes;
  const ids = placedPartsOf(useUi.getState().selected, nodes);
  if (!ids.length) { const m = tr('Select the placed parts to explode first.'); cadLog(m); notify(m); return null; }
  void explodeParts(ids);
  return null;
}

registerCommand({ names: ['SAVEPART'], label: 'Save as part', start: startSavePart });
registerCommand({ names: ['EXPLODEPART'], label: 'Explode part', start: startExplodePart });

// EXPLODE with only placed parts selected is EXPLODEPART; with anything else it is the drafts' explode, unchanged.
explodePlacedParts.run = (ids) => {
  const nodes = useSession.getState().nodes;
  if (!explodeMeansPart(ids, nodes)) return false;
  void explodeParts([...ids]);
  return true;
};
