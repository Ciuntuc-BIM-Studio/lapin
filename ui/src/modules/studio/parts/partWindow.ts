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
 * one engine yet: Edit part opens the part in place there, and says so. New part (P5) opens the window on a new part, or in place there.
 */

import { create } from 'zustand';
import { notify, useUi } from '../../../app/store';
import { engine, engineInBrowser, useSession } from '../../../engine/session';
import { isDesktop } from '../../../engine/files';
import { isGuest } from '../../../engine/share';
import { brand } from '../../../platform/brand';
import { partWindowActions, refreshOpenParts, showPartWindow, type PartDocInfo } from '../../../app/partWindows';
import { t as tr } from '../../../i18n';
import { phrase } from '../../../shell/prompts';
import { needsReview, resourceChoices, summaryLine, type LoadReport, type ResourceChoice } from '../../../app/partLoadReport';
import { keepComputerFile } from '../../../platform/libraries';
import { editPartOfType } from './partEditing';
import { thisPartWindow } from '../../../engine/partDocument';
import { createPart, listFamilies } from '../families/familyApi';
import { blankFamily, type FamilyDef } from '../families/familyModel';
import { freeName } from '../../core/titleBlocks/titleBlockModel';

export type { PartDocInfo } from '../../../app/partWindows';
export { partWindowLabel, partWindowSearch } from '../../../app/partWindows';

const mine = thisPartWindow;

/** The part document this window is bound to, or null in the project's windows. */
export const partDocument = (): string | null => mine?.document ?? null;
export const isPartWindow = (): boolean => mine != null;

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
  void refreshOpenParts();
  return showPartWindow(info);
}

/** Where New part opens its part (stage P5): its own window where one can open (the desktop app, a local engine), else in place. */
export const newPartWhere = (here: { inBrowser: boolean; guest: boolean }): 'window' | 'inPlace' => (!here.inBrowser && !here.guest ? 'window' : 'inPlace');

/** What `part.open` is asked for a new part: a part document on it, the project untouched until Load into project adds it. */
export const newPartRequest = (name: string, def: FamilyDef): { new: { name: string; def: FamilyDef } } => ({ new: { name, def } });

/**
 * New part (docs/plan-parts-editor-window.md §3, §4.4, stage P5; no templates): the Parts editor window on an empty part (New part's box),
 * in a part document of its own; the project has the part only once it is loaded into it. Where no window can open (the web edition, a
 * guest) the part is made in the project as before and `inPlace` opens it there (Edit in place, or the Parts dialog on it); `here`
 * asks for that on purpose (the Library's New in place: Edit in place stays reachable for a new part).
 */
export async function newPart(inPlace: (id: string) => unknown, here = false): Promise<boolean> {
  const names = (await listFamilies().catch(() => [])).map((f) => f.name);
  const name = freeName(tr('Part'), names);
  if (here || newPartWhere({ inBrowser: engineInBrowser, guest: isGuest() }) === 'inPlace') {
    if (!here) notify(IN_PLACE_NOTICE);
    const r = await createPart(name, blankFamily());
    const e = useSession.getState().error;
    if (e || !r) { if (e) notify(e); return false; }
    await inPlace(r.id);
    return true;
  }
  let info: PartDocInfo;
  try { info = await engine.call<PartDocInfo>('part.open', newPartRequest(name, blankFamily())); }
  catch (e) { notify(e instanceof Error ? e.message : String(e)); return false; }
  useUi.setState({ dialog: null });
  void refreshOpenParts();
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

// ------------------------------------------------------------ inside the part window

/**
 * The part window's state: the document's, as the engine last said it; Load into project's report waiting to be confirmed (`review`,
 * with the project's copy changed meanwhile as `conflict`), the resources' choices made in it, and the close prompt.
 */
export const usePartWindow = create<{
  info: PartDocInfo | null; conflict: 'changed' | 'deleted' | null; review: LoadReport | null; choices: Record<string, ResourceChoice>;
  closeAfter: boolean; closing: boolean; closed: boolean; busy: boolean;
}>(() => ({ info: null, conflict: null, review: null, choices: {}, closeAfter: false, closing: false, closed: false, busy: false }));

/** The answer of part.load: its report, or the conflict it asks about with the preview. */
type LoadAnswer = Partial<LoadReport> & { loaded: boolean; conflict?: 'changed' | 'deleted'; cancelled?: boolean; preview?: LoadReport };

/**
 * Load into project (docs/plan-parts-editor-window.md §5, stage P4): what it would do is asked first (`part.loadPreview`); with nothing
 * lost it goes straight through, else the report is shown (values dropped, sizes removed, objects that would not build, resources in
 * conflict) and the user confirms. When the project's copy changed meanwhile (or was deleted), the same report asks Overwrite, Load as
 * a new part or Cancel (decision 5302), and `choice` is the answer. `close`: the window closes once loaded (Load and close).
 * Resolves whether it was loaded.
 */
export async function loadIntoProject(choice?: 'overwrite' | 'new' | 'cancel' | 'reviewed', close = false): Promise<boolean> {
  const st = usePartWindow.getState();
  if (choice === 'cancel') { usePartWindow.setState({ conflict: null, review: null, choices: {}, closeAfter: false }); return false; }
  usePartWindow.setState({ busy: true });
  try {
    if (!choice) {
      const preview = await engine.call<LoadReport>('part.loadPreview', {});
      if (needsReview(preview)) { usePartWindow.setState({ review: preview, conflict: preview.conflict ?? null, choices: {}, closeAfter: close }); return false; }
    }
    const resources = st.review ? resourceChoices(st.review, st.choices) : undefined;
    const args: Record<string, unknown> = {};
    if (choice && choice !== 'reviewed') args.choice = choice;
    if (resources && Object.keys(resources).length) args.resources = resources;
    const r = await engine.call<LoadAnswer>('part.load', args);
    if (r.conflict) { usePartWindow.setState({ conflict: r.conflict, review: r.preview ?? st.review, closeAfter: close || st.closeAfter }); return false; }
    const closeNow = close || st.closeAfter;
    usePartWindow.setState({ conflict: null, review: null, choices: {}, closeAfter: false });
    if (r.loaded) {
      const line = summaryLine(r as LoadReport);
      notify(phrase(line.text, line.vars));
      if (closeNow) await closePartWindow(false);
    }
    return r.loaded;
  } catch (e) {
    notify(e instanceof Error ? e.message : String(e));
    return false;
  } finally { usePartWindow.setState({ busy: false }); }
}

/** Load and close: Load into project, then the window closes (unless Load was cancelled or asks first). */
export const loadAndClose = (): Promise<boolean> => loadIntoProject(undefined, true);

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

/**
 * The part window closed: the document let go in the engine. With changes neither loaded nor saved, the close prompt asks first
 * (§2.4: Load into project, Save to library, Discard or Cancel: `PartClosePrompt`); `ask` false closes at once.
 */
export async function closePartWindow(ask = true): Promise<boolean> {
  if (ask && unsettled()) { usePartWindow.setState({ closing: true }); return false; }
  usePartWindow.setState({ closing: false });
  try { await engine.call('part.close'); } catch { /* already closed */ }
  await closeThisWindow();
  return true;
}

/** The close prompt's answer. */
export async function answerClose(answer: 'load' | 'save' | 'discard' | 'cancel'): Promise<void> {
  usePartWindow.setState({ closing: false });
  if (answer === 'cancel') return;
  if (answer === 'load') { await loadAndClose(); return; }
  if (answer === 'save' && !(await savePartToLibrary())) return;
  await closePartWindow(false);
}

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
  partWindowActions.save = savePartToLibrary;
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
