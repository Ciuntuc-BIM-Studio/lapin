/**
 * The bar over the view while the Parts editor is on (docs/plan-parts-editor.md §4): the part's name, its size, Show model (the rest of
 * the project drawn or hidden; off from the start for a part opened from the library, which has no object of its own in it),
 * Save to library (this computer) and Finish. Overlay of the studio module; nothing when no part is edited.
 */

import { useEffect } from 'react';
import { CircleCheckBig, Eye, EyeOff, HardDriveDownload, PackageCheck, Save, X } from 'lucide-react';
import { create } from 'zustand';
import { notify } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { t as tr } from '../../i18n';
import { setLooks } from '../../platform/looks';
import { keepComputerFile } from '../../platform/libraries';
import { useScope } from '../../platform/scope';
import { DialogFooter } from '../../shell/Dialog';
import { exportPart } from './families/familyApi';
import { editedPartId, finishPart } from './editMode';
import { usePartTree } from './partTreeStore';
import { PartTools } from './PartTools';
import { usePartSketch } from './partSketchStore';
import { Docked } from '../../shell/OverlayDock';
import { answerClose, canLoad, closePartWindow, isPartWindow, loadAndClose, loadIntoProject, savePartFile, savePartToLibrary, usePartWindow } from './parts/partWindow';
import { reportLines, type ResourceChoice } from '../../app/partLoadReport';
import { phrase } from '../../shell/prompts';
import { FamilyTypesButton, FamilyTypesDialog } from './parts/FamilyTypes';

/**
 * Load into project's report before the step (docs/plan-parts-editor-window.md §5.4, stage P4): shown when anything would be lost
 * (values dropped, sizes removed, objects that would not build, a resource in conflict), and when the project's copy changed meanwhile
 * or was deleted (decision 5302: Overwrite, Load as a new part or Cancel, no merge). A resource in conflict is kept as the project has
 * it or brought beside it as „Name (2)”.
 */
export function PartConflict() {
  const conflict = usePartWindow((s) => s.conflict);
  const review = usePartWindow((s) => s.review);
  const choices = usePartWindow((s) => s.choices);
  const busy = usePartWindow((s) => s.busy);
  if (!conflict && !review) return null;
  const cancel = () => void loadIntoProject('cancel');
  const lines = review ? reportLines(review) : [];
  const conflicts = review?.resources.conflicts ?? [];
  return (
    <div className="dialog-backdrop" onMouseDown={(e) => { if (e.target === e.currentTarget) cancel(); }}>
      <div className="dialog part-load-report" role="dialog" aria-label="Load into project" data-dialog={conflict ? 'part-conflict' : 'part-load-report'}>
        <header className="dialog-head"><span className="panel-title">Load into project</span><button type="button" className="icon" onClick={cancel} title="Cancel" aria-label="Cancel"><X size={15} /></button></header>
        <div className="dialog-body">
          {conflict && <p>{conflict === 'changed'
            ? 'The part in the project was changed since you opened it. Overwrite it with this one, load this one as a new part, or cancel?'
            : 'The part is no longer in the project. Load this one as a new part?'}</p>}
          {lines.length > 0 && (
            <ul className="part-load-lines" data-testid="part-load-lines">
              {lines.map((l, i) => <li key={i} className={l.lost ? 'lost' : undefined} data-lost={l.lost ? '' : undefined} data-no-i18n>{phrase(l.text, l.vars)}</li>)}
            </ul>
          )}
          {conflicts.length > 0 && (
            <div className="part-load-resources" data-testid="part-load-resources">
              <p className="muted small">The project has these under the same name, made otherwise. Keep the project's, or bring the part's beside it as a copy:</p>
              {conflicts.map((c) => (
                <label key={c.key} className="row" data-part-resource={c.key}>
                  <span className="grow" data-no-i18n>{c.name}{c.differs.length ? ` (${c.differs.join(', ')})` : ''}</span>
                  <select value={choices[c.key] ?? c.choice} data-field="part-resource-choice"
                    onChange={(e) => usePartWindow.setState({ choices: { ...choices, [c.key]: e.target.value as ResourceChoice } })}>
                    <option value="keep">Keep the project's</option>
                    <option value="rename">Bring the part's as a copy</option>
                  </select>
                </label>
              ))}
            </div>
          )}
        </div>
        <DialogFooter className="row">
          <span className="grow" />
          <button type="button" className="btn" onClick={cancel} data-field="part-conflict-cancel">Cancel</button>
          {conflict
            ? <>
              <button type="button" className="btn" disabled={busy} onClick={() => void loadIntoProject('new')} data-field="part-conflict-new">Load as a new part</button>
              {conflict === 'changed' && <button type="button" className="btn primary" disabled={busy} onClick={() => void loadIntoProject('overwrite')} data-field="part-conflict-overwrite">Overwrite</button>}
            </>
            : <button type="button" className="btn primary" disabled={busy} onClick={() => void loadIntoProject('reviewed')} data-field="part-load-confirm">Load into project</button>}
        </DialogFooter>
      </div>
    </div>
  );
}

/**
 * Closing a part with changes neither loaded nor saved (§2.4): Load into project, Save to library (Save, for a part with a file of its
 * own: stage P6), Discard or Cancel. Load is there only while a project is open.
 */
export function PartClosePrompt() {
  const closing = usePartWindow((s) => s.closing);
  const project = usePartWindow((s) => s.project);
  const hasFile = usePartWindow((s) => !!s.info?.path);
  if (!closing) return null;
  return (
    <div className="dialog-backdrop" onMouseDown={(e) => { if (e.target === e.currentTarget) void answerClose('cancel'); }}>
      <div className="dialog" role="dialog" aria-label="Close the Parts editor" data-dialog="part-close">
        <header className="dialog-head"><span className="panel-title">Close the Parts editor</span><button type="button" className="icon" onClick={() => void answerClose('cancel')} title="Cancel" aria-label="Cancel"><X size={15} /></button></header>
        <div className="dialog-body"><p>{canLoad(project) ? 'The part has changes that are not loaded into the project nor saved.' : 'The part has changes that are not saved.'}</p></div>
        <DialogFooter className="row">
          <button type="button" className="btn" onClick={() => void answerClose('discard')} data-field="part-close-discard">Discard</button>
          <span className="grow" />
          <button type="button" className="btn" onClick={() => void answerClose('cancel')} data-field="part-close-cancel">Cancel</button>
          <button type="button" className={`btn${canLoad(project) ? '' : ' primary'}`} onClick={() => void answerClose('save')} data-field="part-close-save">{hasFile ? 'Save' : 'Save to library'}</button>
          {canLoad(project) && <button type="button" className="btn primary" onClick={() => void answerClose('load')} data-field="part-close-load">Load into project</button>}
        </DialogFooter>
      </div>
    </div>
  );
}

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
  const inWindow = isPartWindow();
  const busy = usePartWindow((s) => s.busy);
  const changed = usePartWindow((s) => !!s.info?.changed);
  const project = usePartWindow((s) => s.project);
  const file = usePartWindow((s) => s.info?.path ?? null);
  const loadable = canLoad(project);
  // In the Parts editor window there is nothing but the part to show.
  const shown = inWindow || modelShown(chosen, tree?.temporary);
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
        {!inWindow && <button type="button" className={`btn small${shown ? ' on' : ''}`} aria-pressed={shown} data-field="part-show-model" title="Draw the rest of the project round the part, or hide it"
          onClick={() => useEditorView.setState({ showModel: !shown })}>{shown ? <Eye size={12} /> : <EyeOff size={12} />}Show model</button>}
        <button type="button" className="btn small" data-field="part-save-library" disabled={!tree.partTypeId} title="Keep the part on this computer: the Library offers it in every project"
          onClick={() => { if (inWindow) void savePartToLibrary(); else if (tree.partTypeId) void saveToLibrary(tree.partTypeId, tree.name); }}><HardDriveDownload size={12} />Save to library</button>
        {inWindow
          ? <>
            <button type="button" className="btn small" data-field="part-save-file" disabled={busy}
              title={file ? 'Save the part to its file' : 'Save the part as a .lapinpart file'} onClick={() => void savePartFile()}><Save size={12} />{file ? 'Save' : 'Save as…'}</button>
            <FamilyTypesButton />
            <span className="muted small" data-field="part-window-state">{!loadable ? 'No project open: open one in the main window to load the part into it' : changed ? 'Changes not loaded into the project' : 'No changes to load'}</span>
            <button type="button" className="btn small primary" data-field="part-load" disabled={busy || !loadable}
              title={loadable ? 'Put the part into the project: its placed objects are updated, their ids kept (one undo step of the project)' : 'No project open: open one in the main window to load the part into it'}
              onClick={() => void loadIntoProject()}><PackageCheck size={12} />Load into project</button>
            <button type="button" className="btn small" data-field="part-load-close" disabled={busy || !loadable} title="Load the part into the project, then close this window"
              onClick={() => void loadAndClose()}>Load and close</button>
            <button type="button" className="btn small" data-field="part-window-close" title="Close the Parts editor window" onClick={() => void closePartWindow()}><X size={12} />Close</button>
          </>
          : <button type="button" className="btn small primary" data-testid="part-bar-finish" title="Leave the Parts editor (Tab or Esc)" onClick={() => void finishPart()}><CircleCheckBig size={12} />Finish part</button>}
        </div>
        {tree.kind === 'formula' && !sketching && <PartTools tree={tree} />}
        {inWindow && <PartConflict />}
        {inWindow && <PartClosePrompt />}
        {inWindow && <FamilyTypesDialog />}
      </div>
    </Docked>
  );
}
