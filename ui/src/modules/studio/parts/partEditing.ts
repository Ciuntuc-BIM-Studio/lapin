/** Getting into the Parts editor from the part (its type): on a placed object of it, or a temporary one the engine makes. */

import { notify, useUi } from '../../../app/store';
import { activeStorey, execute, useSession } from '../../../engine/session';
import { modelBounds } from '../../../viewport/sectionBox';
import { useCamera } from '../../../viewport/camera';
import { editPart, markEditorOpened, releaseEditor } from '../editMode';

/** The placed instances of a part (type): Studio solids typed by it (IfcRelDefinesByType). */
export function instancesOf(typeId: string): string[] {
  const st = useSession.getState();
  const typed = new Set<string>();
  for (const r of st.relations.values()) if (r.class === 'IfcRelDefinesByType' && r.relating === typeId) for (const id of r.related) typed.add(id);
  return [...st.nodes.values()].filter((n) => n.props.operation === 'part' && typed.has(n.id)).map((n) => n.id);
}

const waitFor = async (id: string): Promise<boolean> => {
  for (let i = 0; i < 40; i++) {
    if (useSession.getState().nodes.has(id)) return true;
    await new Promise((r) => setTimeout(r, 50));
  }
  return false;
};

/** The 3D view turned to one element, whole (its own meshes or a shared one). */
export function frameElement(id: string): void {
  const st = useSession.getState(), item = st.render.get(id);
  const box = item ? modelBounds([item], 0, 0, st.meshes) : null;
  if (!box) return;
  const [a, b] = [box.min, box.max];
  const size = Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]);
  useCamera.getState().api?.orbitTo({ target: { x: (a[0] + b[0]) / 2, y: (a[1] + b[1]) / 2, z: (a[2] + b[2]) / 2 }, distance: Math.max(size, 0.1) * 2.2 }, false);
}

/**
 * Opens a part in the Parts editor: closes the dialog, turns to 3D and asks the engine for a placed part to edit on (`studio.openPartEditor`):
 * one of the part's own objects when it has any, else a temporary one that is removed when the editor closes (so nothing is left at
 * the origin). Returns the placed part's id, or null.
 */
export async function editPartOfType(typeId: string): Promise<string | null> {
  const storey = activeStorey();
  if (!storey) { notify('Open a storey first: a part is edited on an object placed on one.'); return null; }
  const r = await execute('studio.openPartEditor', { typeId, storeyId: storey.id }) as { id?: string; temporary?: boolean } | null;
  if (!r?.id) { notify(useSession.getState().error ?? 'The part could not be opened.'); return null; }
  const id = r.id;
  await waitFor(id);
  markEditorOpened(id);
  useUi.setState({ dialog: null, view: '3d', tool: null });
  if (!editPart(id)) { releaseEditor(null); return null; }
  // Framed once its body is drawn.
  for (let i = 0; i < 40 && !useSession.getState().render.get(id); i++) await new Promise((r) => setTimeout(r, 50));
  for (let i = 0; i < 30 && !useCamera.getState().api; i++) await new Promise((r) => setTimeout(r, 100));
  frameElement(id);
  return id;
}
