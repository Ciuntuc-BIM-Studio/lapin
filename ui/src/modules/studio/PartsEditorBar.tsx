/**
 * The bar over the view while the Parts editor is on (docs/plan-parts-editor.md §4): the part's name, its size, Show model (the rest of
 * the project drawn or hidden; off from the start for a part opened from the library, which has no object of its own in it),
 * Save to library (this computer) and Finish. Overlay of the studio module; nothing when no part is edited.
 */

import { useEffect } from 'react';
import { CircleCheckBig, Eye, EyeOff, HardDriveDownload } from 'lucide-react';
import { create } from 'zustand';
import { notify } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { t as tr } from '../../i18n';
import { setLooks } from '../../platform/looks';
import { keepComputerFile } from '../../platform/libraries';
import { useScope } from '../../platform/scope';
import { exportPart } from './families/familyApi';
import { editedPartId, finishPart } from './editMode';
import { usePartTree } from './partTreeStore';
import { PartTools } from './PartTools';
import { usePartSketch } from './partSketchStore';
import { Docked } from '../../shell/OverlayDock';

/** Show model: null follows the part (hidden for a temporary one), else what was chosen. */
export const useEditorView = create<{ showModel: boolean | null }>(() => ({ showModel: null }));

/** Whether the rest of the model is drawn: what was chosen, else drawn unless the part was opened with no object of its own. */
export const modelShown = (chosen: boolean | null, temporary: boolean | undefined): boolean => chosen ?? !temporary;

/** The ids to hide when the model is not shown: everything the edit scope leaves out. */
export const hiddenWhileEditing = (ids: readonly string[], inScope: (id: string) => boolean): Record<string, { hidden: true }> =>
  Object.fromEntries(ids.filter((id) => !inScope(id)).map((id) => [id, { hidden: true as const }]));

/** The part kept on this computer as a .lapinpart (the Library offers it in every project). */
export async function saveToLibrary(typeId: string, name: string): Promise<boolean> {
  const r = await exportPart(typeId);
  if (!r) { const e = useSession.getState().error; if (e) notify(e); return false; }
  await keepComputerFile('lapinpart', name, r.text);
  notify(`Kept on this computer: ${name}.`);
  return true;
}

export function PartsEditorBar() {
  const scope = useScope((s) => s.scope);
  const id = editedPartId(scope);
  const tree = usePartTree(id);
  const chosen = useEditorView((s) => s.showModel);
  const nodes = useSession((s) => s.nodes);
  const sketching = usePartSketch((s) => !!s.viewId);
  const shown = modelShown(chosen, tree?.temporary);
  useEffect(() => { if (!id) useEditorView.setState({ showModel: null }); }, [id]);
  useEffect(() => {
    if (!id || !scope || shown) { setLooks('part-editor', {}); return undefined; }
    setLooks('part-editor', hiddenWhileEditing([...nodes.keys()], (n) => { const node = nodes.get(n); return !!node && scope.includes(node); }));
    return () => setLooks('part-editor', {});
  }, [id, scope, shown, nodes]);
  if (!id || !tree) return null;
  const rename = (name: string) => {
    if (!tree.partTypeId || !name.trim() || name.trim() === tree.name) return;
    void execute('studio.updatePart', { id: tree.partTypeId, name: name.trim() }).then(() => { const e = useSession.getState().error; if (e) notify(e); });
  };
  return (
    <Docked at="tf" order={1}>
      <div className="parts-editor-bar" role="toolbar" aria-label="Parts editor" data-testid="parts-editor-bar">
        <div className="parts-editor-row">
        <span className="parts-editor-title">Parts editor</span>
        <input key={tree.name} defaultValue={tree.name} className="parts-editor-name" aria-label={tr('Part name')} title={tr('The part\'s name')} data-field="part-bar-name" data-no-i18n disabled={!tree.partTypeId}
          onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); else if (e.key === 'Escape') { (e.target as HTMLInputElement).value = tree.name; (e.target as HTMLInputElement).blur(); } }}
          onBlur={(e) => rename(e.target.value)} />
        <button type="button" className={`btn small${shown ? ' on' : ''}`} aria-pressed={shown} data-field="part-show-model" title="Draw the rest of the project round the part, or hide it"
          onClick={() => useEditorView.setState({ showModel: !shown })}>{shown ? <Eye size={12} /> : <EyeOff size={12} />}Show model</button>
        <button type="button" className="btn small" data-field="part-save-library" disabled={!tree.partTypeId} title="Keep the part on this computer: the Library offers it in every project"
          onClick={() => tree.partTypeId && void saveToLibrary(tree.partTypeId, tree.name)}><HardDriveDownload size={12} />Save to library</button>
        <button type="button" className="btn small primary" data-testid="part-bar-finish" title="Leave the Parts editor (Tab or Esc)" onClick={() => void finishPart()}><CircleCheckBig size={12} />Finish part</button>
        </div>
        {tree.kind === 'formula' && !sketching && <PartTools tree={tree} />}
      </div>
    </Docked>
  );
}
