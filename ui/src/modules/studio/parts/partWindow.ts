/**
 * The Parts editor in a window of its own (docs/plan-parts-editor-window.md, decisions 5294–5303, stage P1). Edit part opens the
 * part in a part document of the engine (`part.open`: a model of its own beside the project's, its own undo) shown in its own
 * window: on the desktop a window of the app (a native tab on macOS, merged by Window → Merge All Windows), elsewhere a browser tab
 * on the same local engine. The window is this same interface started with `?document=part:<n>`: its connection is bound to the
 * document (`session.bind`), so everything it shows and does is the part's, and the project's window never sees it. It goes back
 * into the project only by Load into project (`part.load`, one undo step of the project). Edit in place (Tab, a double click) is
 * today's mode, in the project's own view.
 *
 * Where the engine runs in the page (the web edition's worker) or for a guest of a shared session, there is no second window on
 * one engine yet: Edit part opens the part in place there, and says so.
 */

import { create } from 'zustand';
import { notify, useUi } from '../../../app/store';
import { engine, engineInBrowser, useSession } from '../../../engine/session';
import { isDesktop } from '../../../engine/files';
import { isGuest } from '../../../engine/share';
import { brand } from '../../../platform/brand';
import { t as tr } from '../../../i18n';
import { confirmAction } from '../../../shell/prompts';
import { keepComputerFile } from '../../../platform/libraries';
import { editPartOfType } from './partEditing';
import { thisPartWindow } from '../../../engine/partDocument';

/** What `part.open` and the document's events say of a part document. */
export interface PartDocInfo { document: string; name: string; typeId: string; instanceId: string; storeyId: string; sourceTypeId?: string | null; changed?: boolean; existing?: boolean }

const mine = thisPartWindow;

/** The part document this window is bound to, or null in the project's windows. */
export const partDocument = (): string | null => mine?.document ?? null;
export const isPartWindow = (): boolean => mine != null;

/** The URL search of a part document's window. */
export function partWindowSearch(info: Pick<PartDocInfo, 'document' | 'instanceId' | 'typeId' | 'storeyId'>): string {
  const q = new URLSearchParams({ document: info.document, instance: info.instanceId, type: info.typeId, storey: info.storeyId });
  return `?${q.toString()}`;
}

/** A part document's window label (desktop) or tab name (browser): one per document. */
export const partWindowLabel = (document: string): string => `part-${document.slice('part:'.length)}`;

/** Whether Edit part can open a window of its own here: the engine is a local one the new window can reach too, and this is not a guest. */
export const partWindowsHere = (): boolean => !engineInBrowser && !isGuest();

/** The notice when the part opens in place instead (the web edition, a guest). */
export const IN_PLACE_NOTICE = 'The Parts editor window needs the desktop app: the part opens in place here.';

/**
 * Edit part: the part (its type's id) in the Parts editor window, its placed part `instanceId` giving the test values. Where no
 * window can be opened, in place. Resolves when the window was asked to open (or the part opened in place).
 */
export async function editPartInWindow(typeId: string, instanceId?: string | null): Promise<boolean> {
  if (!partWindowsHere()) {
    notify(IN_PLACE_NOTICE);
    return (await editPartOfType(typeId)) != null;
  }
  let info: PartDocInfo;
  try { info = await engine.call<PartDocInfo>('part.open', { typeId, instanceId: instanceId ?? null }); }
  catch (e) { notify(e instanceof Error ? e.message : String(e)); return false; }
  useUi.setState({ dialog: null });
  return showPartWindow(info);
}

/** The part (type) a placed part is of, from the relations the window holds; null for anything else. */
export function partTypeOf(id: string): string | null {
  const st = useSession.getState();
  if (st.nodes.get(id)?.props.operation !== 'part') return null;
  for (const r of st.relations.values()) if (r.class === 'IfcRelDefinesByType' && r.related.includes(id)) return r.relating;
  return null;
}

/** Edit part on the selected placed part (the ribbon's Edit part). */
export async function editSelectedPartInWindow(): Promise<boolean> {
  if (isPartWindow()) { notify('This is the Parts editor window already.'); return false; }
  const id = useUi.getState().selection;
  const type = id ? partTypeOf(id) : null;
  if (!id || !type) { notify('Select one placed part first.'); return false; }
  return editPartInWindow(type, id);
}

/** The window of a part document brought forward, or opened. */
async function showPartWindow(info: PartDocInfo): Promise<boolean> {
  const label = partWindowLabel(info.document);
  const title = `${brand.name} · ${tr('Parts editor')} · ${info.name}`;
  if (isDesktop()) {
    const { WebviewWindow } = await import('@tauri-apps/api/webviewWindow');
    const open = await WebviewWindow.getByLabel(label);
    if (open) { await open.setFocus(); return true; }
    const w = new WebviewWindow(label, { url: `index.html${partWindowSearch(info)}`, title, width: 1280, height: 860,
      // On macOS the app's windows share one tabbing identifier: Window → Merge All Windows makes the part a tab of the main window.
      tabbingIdentifier: 'lapin', dragDropEnabled: false });
    return await new Promise<boolean>((resolve) => {
      void w.once('tauri://created', () => resolve(true));
      void w.once('tauri://error', (e) => { notify(`The Parts editor window could not open: ${String(e.payload)}`); resolve(false); });
    });
  }
  // A browser on the local engine (pnpm dev, the guide): a tab of its own, named after the document, so opening it again brings it forward.
  const url = new URL(window.location.href);
  url.search = partWindowSearch(info);
  const tab = window.open(url.toString(), `lapin-${label}`);
  if (!tab) { notify('The Parts editor window could not open: allow this page to open windows.'); return false; }
  tab.focus();
  return true;
}

// ------------------------------------------------------------ inside the part window

/** The part window's state: the document's, as the engine last said it, and the question Load into project asks. */
export const usePartWindow = create<{ info: PartDocInfo | null; conflict: 'changed' | 'deleted' | null; closed: boolean; busy: boolean }>(() => ({ info: null, conflict: null, closed: false, busy: false }));

/** The answer of part.load. */
interface LoadAnswer { loaded: boolean; conflict?: 'changed' | 'deleted'; cancelled?: boolean; name?: string; added?: boolean; updated?: number }

/**
 * Load into project (docs/plan-parts-editor-window.md §5): the part goes into the project, its placed objects updated in place. When
 * the project's copy changed meanwhile (or was deleted), the window asks (Overwrite, Load as a new part, Cancel: decision 5302) and
 * `choice` is its answer. Resolves whether it was loaded.
 */
export async function loadIntoProject(choice?: 'overwrite' | 'new' | 'cancel'): Promise<boolean> {
  usePartWindow.setState({ busy: true });
  try {
    const r = await engine.call<LoadAnswer>('part.load', choice ? { choice } : {});
    if (r.conflict) { usePartWindow.setState({ conflict: r.conflict }); return false; }
    usePartWindow.setState({ conflict: null });
    if (r.loaded) notify(r.added ? tr('Loaded into the project as a new part.') : tr('Loaded into the project.'));
    return r.loaded;
  } catch (e) {
    notify(e instanceof Error ? e.message : String(e));
    return false;
  } finally { usePartWindow.setState({ busy: false }); }
}

/** Save to library from the part window: the part's file kept on this computer (the Library offers it in every project); its changes count as saved. */
export async function savePartToLibrary(): Promise<boolean> {
  try {
    const r = await engine.call<{ text: string; file: string; name: string }>('part.save');
    await keepComputerFile('lapinpart', r.name, r.text);
    notify(`Kept on this computer: ${r.name}.`);
    return true;
  } catch (e) { notify(e instanceof Error ? e.message : String(e)); return false; }
}

/** Whether the part has changes that neither Load into project nor Save to library took. */
export const unsettled = (): boolean => !!usePartWindow.getState().info?.changed;

/** The part window closed: the document let go in the engine (asked first when it holds changes not loaded nor saved). */
export async function closePartWindow(ask = true): Promise<boolean> {
  if (ask && unsettled() && !(await confirmLoss())) return false;
  try { await engine.call('part.close'); } catch { /* already closed */ }
  await closeThisWindow();
  return true;
}

/** Asked before a part with changes not loaded nor saved is closed. */
const confirmLoss = (): Promise<boolean> => confirmAction('The part has changes that are not loaded into the project nor saved. Close and lose them?');

async function closeThisWindow(): Promise<void> {
  if (isDesktop()) {
    const { getCurrentWindow } = await import('@tauri-apps/api/window');
    await getCurrentWindow().destroy();
  } else window.close();
}

/**
 * The part window started (boot.tsx): bound to its document before the model is read (session.ts), the document's state followed,
 * the Parts editor opened on its placed part once that is drawn, the window's close asking first.
 */
export function startPartWindow(): void {
  if (!mine) return;
  useUi.setState({ screen: 'workspace', view: '3d', ...(mine.storeyId ? { storeyId: mine.storeyId } : {}) });
  engine.onEvent('part.state', (d) => { const info = d as PartDocInfo; if (info.document === mine.document) { usePartWindow.setState({ info }); document.title = `${brand.name} · ${tr('Parts editor')} · ${info.name}`; } });
  engine.onEvent('part.closed', (d) => { if ((d as { document?: string }).document === mine.document) { usePartWindow.setState({ closed: true }); void closeThisWindow(); } });
  // Each model change may change whether the part is settled: asked again, a moment after the last.
  let again: ReturnType<typeof setTimeout> | undefined;
  useSession.subscribe((s, before) => {
    if (s.version === before.version) return;
    clearTimeout(again);
    again = setTimeout(() => void refreshPartInfo(), 250);
  });
  if (isDesktop()) {
    void import('@tauri-apps/api/window').then(({ getCurrentWindow }) => getCurrentWindow().onCloseRequested((e) => { e.preventDefault(); void closePartWindow(); }));
  } else {
    window.addEventListener('beforeunload', (e) => { if (unsettled() && !usePartWindow.getState().closed) e.preventDefault(); });
  }
  void openEditorWhenReady();
}

/** The document's state asked of the engine. */
export async function refreshPartInfo(): Promise<void> {
  if (!mine) return;
  try {
    const r = await engine.call<{ documents: PartDocInfo[] }>('part.list');
    const info = r.documents.find((x) => x.document === mine.document);
    if (info) usePartWindow.setState({ info });
  } catch { /* the engine restarting */ }
}

/** Once the part's placed object is in the window's model, the Parts editor opened on it (today's editor, in the part's own model). */
async function openEditorWhenReady(): Promise<void> {
  if (!mine?.typeId || !mine.instanceId) return;
  for (let i = 0; i < 200 && !useSession.getState().nodes.has(mine.instanceId); i++) await new Promise((r) => setTimeout(r, 50));
  if (!useSession.getState().nodes.has(mine.instanceId)) return;
  await refreshPartInfo();
  const info = usePartWindow.getState().info;
  if (info) document.title = `${brand.name} · ${tr('Parts editor')} · ${info.name}`;
  await editPartOfType(mine.typeId);
}
