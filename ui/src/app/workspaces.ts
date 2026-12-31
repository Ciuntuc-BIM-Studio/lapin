/**
 * The user's own workspaces (forum topic 539, decisions 5230–5239): several, each with a name, listed beside the built-in ones; what is
 * kept for a workspace by its id (the floating toolbar, the ribbon's place, the quick tools, the custom tabs shown in it) goes with it
 * when it is copied, and is cleared when it is deleted; a workspace goes to a small JSON file and comes back from one.
 * The settings themselves (the list, the tabs) are app/interface.ts; this joins them to what else is kept per workspace.
 */

import { readWorkspaceFile, setInterface, useInterface, workspaceFileText, workspaceIds, workspaceName, visibleTabIds, withNewWorkspace, withWorkspaceCopied as copySettings, withWorkspaceDeleted, withWorkspaceMoved, withWorkspaceRenamed, type TabRef, type WorkspaceFile } from './interface';
import { EXPORT_FORMAT, MY_TAB, addMyTab, changeMyTabs, exportTab, importTab, tabInWorkspace, tabList, useMyTools, withTabShownIn, withWorkspaceCopied as copyTabs, withoutWorkspace } from './myTools';
import { dockOf, readWorkspaceDock, setDockOf, useRibbonDock } from './ribbonDock';
import { readHotbars, setSlots, useHotbars, WORKSPACE_HOTBAR } from './hotbar';
import { usePrefs } from './prefs';
import { hotbarIds } from '../platform/modules';
import { pickFile, safeFileName, saveFile } from '../engine/files';

/** What is kept for a workspace apart from its tabs, copied to another. */
function copyKept(from: string, to: string): void {
  const dock = dockOf(useRibbonDock.getState(), from);
  if (dock.place || dock.railPlace || dock.bar) setDockOf(to, dock);
  const own = useHotbars.getState()[from];
  if (own) setSlots(to, [...own]);
  else if (usePrefs.getState().roleHotbars && WORKSPACE_HOTBAR[from]) setSlots(to, hotbarIds(undefined, from));
  const tabs = useMyTools.getState().tabs;
  if (tabs.some((t) => t.workspaces?.includes(from))) changeMyTabs((all) => copyTabs(all, from, to));
}

/** A new workspace of the user's own with the tabs of `from` (none: the current workspace); `withKept` copies what is kept for it too (a duplicate). Its id, or null at the limit. */
export function addWorkspace(name: string, available: readonly TabRef[], from = useInterface.getState().workspace, withKept = false): string | null {
  const s = useInterface.getState();
  const made = withKept ? copySettings(s, from, available, name) : withNewWorkspace(s, name, visibleTabIds({ workspace: from, workspaces: s.workspaces }, available));
  if (!made.id) return null;
  setInterface(made.s);
  if (withKept) copyKept(from, made.id);
  return made.id;
}


export const renameWorkspace = (id: string, name: string): void => setInterface(withWorkspaceRenamed(useInterface.getState(), id, name));

export const moveWorkspace = (id: string, by: -1 | 1): void => setInterface(withWorkspaceMoved(useInterface.getState(), id, by));

/** A workspace of the user's own deleted with what is kept for it. */
export function deleteWorkspace(id: string): void {
  const s = useInterface.getState();
  if (!s.workspaces.some((w) => w.id === id)) return;
  setInterface(withWorkspaceDeleted(s, id));
  setDockOf(id, null);
  setSlots(id, null);
  if (useMyTools.getState().tabs.some((t) => t.workspaces?.includes(id))) changeMyTabs((tabs) => withoutWorkspace(tabs, id));
}

/** A custom tab shown or hidden in a workspace. */
export function showCustomTab(tabId: string, workspace: string, shown: boolean): void {
  changeMyTabs((tabs) => withTabShownIn(tabs, tabId, workspace, shown, workspaceIds(useInterface.getState())));
}

/** A new custom tab made in the workspace's Workspaces dialog: it shows in that workspace only. Its id, or null at the limit. */
export function addCustomTabFor(workspace: string, name: string): string | null {
  let id: string | null = null;
  changeMyTabs((tabs) => {
    const r = addMyTab(tabs, name);
    id = r.id;
    return r.id ? withTabShownIn(r.tabs, r.id, workspace, false, workspaceIds(useInterface.getState())).map((t) => (t.id === r.id ? { ...t, workspaces: [workspace] } : t)) : r.tabs;
  });
  return id;
}

// ---- as a file

/** The custom tabs a workspace shows (not My tools), as they are exported. */
const tabsOf = (workspace: string) => tabList(useMyTools.getState().tabs).filter((t) => t.id !== MY_TAB && tabInWorkspace(t, workspace));

/** The file's content for a workspace: its name and tabs, its custom tabs, and what is kept for it. */
export function workspaceFor(id: string, available: readonly TabRef[]): string {
  const s = useInterface.getState();
  const own = visibleTabIds({ workspace: id, workspaces: s.workspaces }, available);
  const dock = dockOf(useRibbonDock.getState(), id);
  const hotbar = useHotbars.getState()[id];
  const kept: Record<string, unknown> = {};
  if (dock.place || dock.railPlace || dock.bar) kept.dock = dock;
  if (hotbar) kept.hotbar = hotbar;
  const customTabs = tabsOf(id).map((t) => JSON.parse(exportTab(t)) as unknown);
  return workspaceFileText({ name: workspaceName(s, id), tabs: own, ...(customTabs.length ? { customTabs } : {}), ...(Object.keys(kept).length ? { kept } : {}) });
}

export async function exportWorkspace(id: string, available: readonly TabRef[]): Promise<void> {
  const name = workspaceName(useInterface.getState(), id);
  await saveFile(new TextEncoder().encode(workspaceFor(id, available)), `${safeFileName(name, 'workspace')}.json`, 'application/json');
}

/** A workspace made from a file's text; its id and how many custom tabs were left out (there can be only so many), or null when the text is not a workspace file. */
export function addWorkspaceFromText(text: string): { id: string; leftOut: number } | null {
  const f: WorkspaceFile | null = readWorkspaceFile(text);
  if (!f) return null;
  const made = withNewWorkspace(useInterface.getState(), f.name, f.tabs);
  if (!made.id) return null;
  setInterface(made.s);
  const id = made.id;
  let leftOut = 0;
  for (const raw of f.customTabs ?? []) {
    const tab = raw && typeof raw === 'object' ? importTab(JSON.stringify({ ...(raw as object), format: EXPORT_FORMAT })) : null;
    if (!tab) continue;
    let added: string | null = null;
    changeMyTabs((tabs) => {
      const r = addMyTab(tabs, tab.label);
      added = r.id;
      return r.id ? r.tabs.map((t) => (t.id === r.id ? { ...t, groups: tab.groups, workspaces: [id] } : t)) : r.tabs;
    });
    if (!added) leftOut++;
  }
  const kept = f.kept ?? {};
  if (kept.dock) setDockOf(id, readWorkspaceDock(kept.dock));
  if (kept.hotbar) { const slots = readHotbars({ [id]: kept.hotbar })[id]; if (slots) setSlots(id, slots); }
  return { id, leftOut };
}

/** A workspace file chosen and read in; null when none was chosen. `false`: the file is not a workspace. */
export async function importWorkspace(): Promise<{ id: string; leftOut: number } | null | false> {
  const file = await pickFile('Workspace', 'json');
  if (!file) return null;
  return addWorkspaceFromText(new TextDecoder().decode(file.bytes)) ?? false;
}
