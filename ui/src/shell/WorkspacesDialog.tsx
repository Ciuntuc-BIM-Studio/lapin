/**
 * View → Interface… → Workspaces…, and the workspace switcher's Workspaces… (forum topic 539, decisions 5230–5239): the list of
 * workspaces on one side (the built-in ones, then the user's own), the tabs of the selected one on the other, shown or hidden and
 * in order; a new workspace, a copy, a new name, a delete, a place in the list; a workspace to a small file and back. The custom
 * ribbon tabs are here too: which workspaces show each one, a new one, a new name, a delete. A built-in workspace is not changed:
 * it is copied first. Everything is kept on this computer, as the interface settings are.
 */

import { ChevronDown, ChevronLeft, ChevronRight, ChevronUp, X } from 'lucide-react';
import { useState } from 'react';
import { useUi, notify } from '../app/store';
import { ALWAYS_SHOWN_TABS, MAX_WORKSPACES, chooseWorkspace, isBuiltinWorkspace, moveTab, showTab, useInterface, visibleTabIds, workspaceIds, workspaceName } from '../app/interface';
import { MY_TAB, NEW_TAB, tabInWorkspace, tabList, useMyTools, changeMyTabs, moveMyTab } from '../app/myTools';
import { addCustomTabFor, addWorkspace, deleteWorkspace, exportWorkspace, importWorkspace, moveWorkspace, renameWorkspace, showCustomTab } from '../app/workspaces';
import { ribbonTabs } from '../platform/modules';
import { confirmAction, promptText } from './prompts';
import { deleteCustomTab, openMyToolsDialog, renameCustomTab } from './MyToolsBand';
import { DialogFooter } from './Dialog';

export function WorkspacesDialog() {
  const s = useInterface();
  const myTabs = useMyTools((m) => m.tabs);
  const [picked, setPicked] = useState<string>(s.workspace);
  const all = ribbonTabs();
  const ids = workspaceIds(s);
  const id = ids.includes(picked) ? picked : s.workspace;
  const own = !isBuiltinWorkspace(id);
  const shownIds = visibleTabIds({ workspace: id, workspaces: s.workspaces }, all);
  const customTabs = tabList(myTabs).filter((t) => t.id !== MY_TAB);
  const close = () => useUi.setState({ dialog: null });
  const atLimit = s.workspaces.length >= MAX_WORKSPACES;
  const limit = () => notify('There are as many workspaces as there can be.');

  const create = async (copyOf?: string) => {
    const base = copyOf ? `${workspaceName(s, copyOf)} copy` : 'New workspace';
    const name = await promptText(copyOf ? 'Name of the copy' : 'Name of the new workspace', base);
    if (name === null) return;
    const made = addWorkspace(name || base, all, copyOf ?? id, !!copyOf);
    if (made) setPicked(made); else limit();
  };
  const rename = async () => {
    const name = await promptText('Name of the workspace', workspaceName(s, id));
    if (name !== null) renameWorkspace(id, name);
  };
  const remove = async () => {
    if (!(await confirmAction('Delete the workspace {name}? Its quick tools and floating toolbar go with it.', { name: workspaceName(s, id) }))) return;
    deleteWorkspace(id);
    setPicked('all');
  };
  const doImport = async () => {
    const r = await importWorkspace();
    if (r === null) return;
    if (r === false) { notify('The file is not a workspace file.'); return; }
    setPicked(r.id);
    if (r.leftOut > 0) notify('Some custom tabs were left out: there are as many as there can be.');
  };
  const newTab = async () => {
    const name = await promptText('Name of the new tab', NEW_TAB);
    if (name === null) return;
    if (!addCustomTabFor(id, name || NEW_TAB)) notify('There are as many custom tabs as there can be.');
  };
  const at = s.workspaces.findIndex((w) => w.id === id);

  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Workspaces" onMouseDown={(e) => { if (e.target === e.currentTarget) close(); }}>
      <div className="dialog workspaces-dialog" data-testid="workspaces-dialog">
        <header className="dialog-head">
          <span className="panel-title">Workspaces</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body workspaces-body">
          <div className="ws-list-col">
            <span className="part-label">Workspaces</span>
            <div className="ws-list" role="listbox" aria-label="Workspaces" data-testid="workspace-list">
              {ids.map((w) => (
                <button type="button" key={w} role="option" aria-selected={w === id} data-workspace={w} className={`ws-item${w === id ? ' on' : ''}`}
                  onClick={() => setPicked(w)} onDoubleClick={() => chooseWorkspace(w)}>
                  <span className="ws-name"><span data-no-i18n={isBuiltinWorkspace(w) ? undefined : true}>{workspaceName(s, w)}</span></span>
                  {w === s.workspace && <span className="muted small">In use</span>}
                </button>
              ))}
            </div>
            <div className="ws-actions">
              <button type="button" className="btn" data-action="ws-new" disabled={atLimit} onClick={() => void create()}>New…</button>
              <button type="button" className="btn" data-action="ws-duplicate" disabled={atLimit} onClick={() => void create(id)}>Duplicate…</button>
              <button type="button" className="btn" data-action="ws-rename" disabled={!own} onClick={() => void rename()}>Rename…</button>
              <button type="button" className="btn" data-action="ws-delete" disabled={!own} onClick={() => void remove()}>Delete…</button>
              <button type="button" className="icon mini" title="Move up" aria-label="Move up" disabled={!own || at <= 0} onClick={() => moveWorkspace(id, -1)}><ChevronUp size={13} /></button>
              <button type="button" className="icon mini" title="Move down" aria-label="Move down" disabled={!own || at >= s.workspaces.length - 1} onClick={() => moveWorkspace(id, 1)}><ChevronDown size={13} /></button>
            </div>
            <div className="ws-actions">
              <button type="button" className="btn" data-action="ws-import" disabled={atLimit} onClick={() => void doImport()}>Import…</button>
              <button type="button" className="btn" data-action="ws-export" onClick={() => void exportWorkspace(id, all)}>Export…</button>
            </div>
          </div>
          <div className="ws-tabs-col">
            <span className="part-label">Tabs of <b data-no-i18n={own ? true : undefined}>{workspaceName(s, id)}</b></span>
            <div className="tab-order ws-tabs" role="group" aria-label="Tabs" data-testid="workspace-tabs">
              {[...shownIds, ...all.map((t) => t.id).filter((x) => !shownIds.includes(x))].map((tid) => {
                const t = all.find((x) => x.id === tid)!;
                const fixed = ALWAYS_SHOWN_TABS.includes(tid);
                const i = shownIds.indexOf(tid);
                return (
                  <span key={tid} className="tab-slot">
                    <label className="check small" title={fixed ? 'Always shown: Interface… is here' : undefined}>
                      <input type="checkbox" checked={i >= 0} disabled={fixed || !own} onChange={(e) => showTab(tid, e.target.checked, all, id)} /> <span data-i18n-ctx={t.i18nCtx}>{t.label}</span>
                    </label>
                    {i >= 0 && own && <>
                      <button type="button" className="icon mini" title="Move left" aria-label="Move left" disabled={i === 0} onClick={() => moveTab(tid, -1, all, id)}><ChevronLeft size={12} /></button>
                      <button type="button" className="icon mini" title="Move right" aria-label="Move right" disabled={i === shownIds.length - 1} onClick={() => moveTab(tid, 1, all, id)}><ChevronRight size={12} /></button>
                    </>}
                  </span>
                );
              })}
            </div>
            {!own && <p className="muted small">A built-in workspace stays as it is. Duplicate it to change its tabs.</p>}
            <span className="part-label">Custom tabs</span>
            <div className="ws-custom" data-testid="workspace-custom-tabs">
              <div className="tab-slot ws-custom-row"><span className="muted small">My tools</span><span className="muted small">Shown in every workspace</span></div>
              {customTabs.map((t, i) => (
                <div key={t.id} className="tab-slot ws-custom-row" data-tab={t.id}>
                  <label className="check small">
                    <input type="checkbox" checked={tabInWorkspace(t, id)} onChange={(e) => showCustomTab(t.id, id, e.target.checked)} /> <span data-no-i18n>{t.label}</span>
                  </label>
                  <button type="button" className="btn" onClick={() => void promptText('Name of the tab', t.label).then((n) => { if (n !== null) renameCustomTab(t.id, n); })}>Rename…</button>
                  <button type="button" className="btn" onClick={() => openMyToolsDialog(t.id)}>Edit tools…</button>
                  <button type="button" className="icon mini" title="Move tab left" aria-label="Move tab left" disabled={i === 0} onClick={() => changeMyTabs((tabs) => moveMyTab(tabs, t.id, -1))}><ChevronUp size={12} /></button>
                  <button type="button" className="icon mini" title="Move tab right" aria-label="Move tab right" disabled={i === customTabs.length - 1} onClick={() => changeMyTabs((tabs) => moveMyTab(tabs, t.id, 1))}><ChevronDown size={12} /></button>
                  <button type="button" className="btn" onClick={() => void deleteCustomTab(t.id)}>Delete…</button>
                </div>
              ))}
              <div><button type="button" className="btn" data-action="ws-new-tab" onClick={() => void newTab()}>New custom tab…</button></div>
            </div>
            <span className="muted small">A custom tab shows only in the workspaces ticked for it; a new one starts in this workspace only. Everything here is kept on this computer.</span>
          </div>
        </div>
        <DialogFooter>
          <button type="button" className="btn" onClick={() => useUi.setState({ dialog: 'interface' })}>Interface…</button>
          <span className="grow" />
          <button type="button" className="btn" disabled={id === s.workspace} onClick={() => chooseWorkspace(id)}>Use this workspace</button>
          <button type="button" className="btn primary" onClick={close}>Done</button>
        </DialogFooter>
      </div>
    </div>
  );
}
