/**
 * Steps made by the 3D tools while a part is edited belong to the part (docs/plan-parts-editor.md §3): `studio.addPartStep` on the
 * edited placed part, so every object of it, the ones placed later and the .lapinpart have them. Outside the Parts editor (and
 * for a Studio solid that is not a placed part) the tools make the object's own step, `studio.addFeature`, as they always did.
 */

import { execute, useSession } from '../../engine/session';
import { editedPartId } from './editMode';
import { stepCall } from './partsEditorModel';

/** The placed part being edited, when it is one (a plain Studio solid in the edit mode keeps its own steps). */
export function editedPlacedPart(): string | null {
  const id = editedPartId();
  return id && useSession.getState().nodes.get(id)?.props.operation === 'part' ? id : null;
}

/** The command and arguments for a step, by what is being edited. */
export const stepRequest = (args: { id?: string; ids?: string[]; feature: Record<string, unknown> }) => stepCall(editedPlacedPart(), args);

/** Makes the step: the part's while a part is edited, else the object's. */
export const addStep = (args: { id?: string; ids?: string[]; feature: Record<string, unknown> }): Promise<unknown> => {
  const r = stepRequest(args);
  return execute(r.command, r.args);
};
